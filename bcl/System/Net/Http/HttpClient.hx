// Ein kleiner HTTP/1.1-Client (GET und POST) über TcpClient/NetworkStream.
// Antworten mit Content-Length, chunked Transfer-Encoding und ohne
// Längenangabe (bis zur Verbindungsschließung) werden gelesen. Jede
// Anfrage baut ihre eigene Verbindung auf und schließt sie
// ("Connection: close") — ein Verbindungspool ist bewusst nicht Teil der
// Mini-Version.
using System.Collections;
using System.IO;

namespace System.Net.Http
{
    public class HttpClient
    {
        /// GET: holt die Ressource an der URL ("http://host:port/pfad").
        public static HttpResponse Get(string url)
        {
            return HttpClient.SendRequest("GET", url, "", "");
        }

        /// POST: sendet einen Körper (z. B. "application/json").
        public static HttpResponse Post(string url, string contentType, string body)
        {
            return HttpClient.SendRequest("POST", url, contentType, body);
        }

        private static HttpResponse SendRequest(string method, string url, string contentType, string body)
        {
            string host;
            int port;
            string path;
            HttpClient.ParseUrl(url, out host, out port, out path);

            using (TcpClient client = new TcpClient(host, port))
            {
                NetworkStream stream = client.GetStream();

                // Anfrage bauen: Kopfzeilen, dann (bei POST) der Körper.
                string request = method + " " + path + " HTTP/1.1\r\n";
                request = request + "Host: " + host + ":" + port.ToString() + "\r\n";
                request = request + "Connection: close\r\n";
                byte[] bodyBytes = new byte[0];
                if (method == "POST")
                {
                    bodyBytes = HttpClient.EncodeUtf8(body);
                    request = request + "Content-Type: " + contentType + "\r\n";
                    request = request + "Content-Length: " + bodyBytes.Length.ToString() + "\r\n";
                }
                request = request + "\r\n";

                byte[] headerBytes = HttpClient.EncodeUtf8(request);
                if (method == "POST")
                {
                    byte[] alles = new byte[headerBytes.Length + bodyBytes.Length];
                    for (int i = 0; i < headerBytes.Length; i++) { alles[i] = headerBytes[i]; }
                    for (int i = 0; i < bodyBytes.Length; i++) { alles[headerBytes.Length + i] = bodyBytes[i]; }
                    stream.Write(alles, 0, alles.Length);
                }
                else
                {
                    stream.Write(headerBytes, 0, headerBytes.Length);
                }

                // Statuszeile: "HTTP/1.1 200 OK" — Code ab Position 9.
                TextStreamReader reader = new TextStreamReader(stream);
                string statusLine = reader.ReadLine();
                if (statusLine == null || !statusLine.StartsWith("HTTP/"))
                {
                    throw new SocketException("Keine gültige HTTP-Antwort" + (statusLine == null ? " (Verbindung geschlossen)." : ": " + statusLine));
                }
                if (statusLine.Length < 12)
                {
                    throw new SocketException("Ungültige Statuszeile: " + statusLine);
                }
                int statusCode = Int32.Parse(statusLine.Substring(9, 3));
                string reasonPhrase = statusLine.Length > 13 ? statusLine.Substring(13, statusLine.Length - 13) : "";

                // Kopfzeilen bis zur Leerzeile.
                Dictionary<string, string> headers = new Dictionary<string, string>();
                while (true)
                {
                    string line = reader.ReadLine();
                    if (line == null || line.Length == 0) { break; }
                    int colon = line.IndexOf(":");
                    if (colon > 0)
                    {
                        string name = line.Substring(0, colon).ToLower();
                        string value = line.Substring(colon + 1, line.Length - colon - 1).Trim();
                        headers[name] = value;
                    }
                }

                byte[] bodyResult = HttpClient.ReadBody(reader, stream, headers);
                return new HttpResponse(statusCode, reasonPhrase, headers, bodyResult);
            }
        }

        // http://host[:port]/pfad — Port standardmäßig 80, Pfad "/".
        public static void ParseUrl(string url, out string host, out int port, out string path)
        {
            if (!url.StartsWith("http://"))
            {
                throw new ArgumentException("Nur http://-URLs werden unterstützt: " + url);
            }
            string rest = url.Substring(7, url.Length - 7);
            int slash = rest.IndexOf("/");
            string hostPort;
            if (slash < 0)
            {
                hostPort = rest;
                path = "/";
            }
            else
            {
                hostPort = rest.Substring(0, slash);
                path = rest.Substring(slash, rest.Length - slash);
            }
            int colon = hostPort.IndexOf(":");
            if (colon < 0)
            {
                host = hostPort;
                port = 80;
            }
            else
            {
                host = hostPort.Substring(0, colon);
                port = Int32.Parse(hostPort.Substring(colon + 1, hostPort.Length - colon - 1));
            }
        }

        // Liest den Körper: chunked (Transfer-Encoding), Content-Length oder
        // bis zum Verbindungsende (keine Längenangabe).
        private static byte[] ReadBody(TextStreamReader reader, NetworkStream stream, Dictionary<string, string> headers)
        {
            string transfer = "";
            if (headers.ContainsKey("transfer-encoding")) { transfer = headers["transfer-encoding"].ToLower(); }
            if (transfer.Contains("chunked"))
            {
                return HttpClient.ReadChunked(reader, stream);
            }
            if (headers.ContainsKey("content-length"))
            {
                int count = Int32.Parse(headers["content-length"]);
                byte[] result = new byte[count];
                int received = 0;
                while (received < count)
                {
                    int n = stream.Read(result, received, count - received);
                    if (n <= 0) { break; }
                    received = received + n;
                }
                return result;
            }

            // Keine Längenangabe: bis die Gegenseite schließt.
            List<int> byteList = new List<int>();
            byte[] buffer = new byte[4096];
            while (true)
            {
                int n = stream.Read(buffer, 0, 4096);
                if (n <= 0) { break; }
                for (int i = 0; i < n; i++) { byteList.Add(buffer[i]); }
            }
            byte[] ergebnis = new byte[byteList.Count];
            for (int i = 0; i < byteList.Count; i++) { ergebnis[i] = byteList[i]; }
            return ergebnis;
        }

        // Chunked: Größenzeile (Hex), Bytes, Leerzeile — bis Größe 0. Danach
        // werden optionale Trailer-Zeilen bis zur Leerzeile überlesen.
        private static byte[] ReadChunked(TextStreamReader reader, NetworkStream stream)
        {
            List<int> byteList = new List<int>();
            while (true)
            {
                string line = reader.ReadLine();
                if (line == null) { break; }
                int size = HttpClient.ParseHex(line);
                if (size == 0)
                {
                    while (true)
                    {
                        string trailer = reader.ReadLine();
                        if (trailer == null || trailer.Length == 0) { break; }
                    }
                    break;
                }
                byte[] chunk = new byte[size];
                int received = 0;
                while (received < size)
                {
                    int n = stream.Read(chunk, received, size - received);
                    if (n <= 0) { break; }
                    received = received + n;
                }
                for (int i = 0; i < received; i++) { byteList.Add(chunk[i]); }
                reader.ReadLine();   // CRLF nach dem Chunk
            }
            byte[] ergebnis = new byte[byteList.Count];
            for (int i = 0; i < byteList.Count; i++) { ergebnis[i] = byteList[i]; }
            return ergebnis;
        }

        // Größenzeile in Hex; der Rest der Zeile (Extensions wie ";ext")
        // wird ignoriert.
        private static int ParseHex(string text)
        {
            int value = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                int digit;
                if (c >= '0' && c <= '9') { digit = c - '0'; }
                else if (c >= 'a' && c <= 'f') { digit = c - 'a' + 10; }
                else if (c >= 'A' && c <= 'F') { digit = c - 'A' + 10; }
                else { break; }
                value = value * 16 + digit;
            }
            return value;
        }

        // String -> UTF-8-Bytes (1–3 Bytes pro Zeichen, wie in der BCL üblich).
        private static byte[] EncodeUtf8(string text)
        {
            List<int> byteList = new List<int>();
            for (int i = 0; i < text.Length; i++)
            {
                int c = text[i];
                if (c < 0x80)
                {
                    byteList.Add(c);
                }
                else if (c < 0x800)
                {
                    byteList.Add(0xC0 | (c >> 6));
                    byteList.Add(0x80 | (c & 0x3F));
                }
                else
                {
                    byteList.Add(0xE0 | (c >> 12));
                    byteList.Add(0x80 | ((c >> 6) & 0x3F));
                    byteList.Add(0x80 | (c & 0x3F));
                }
            }
            byte[] ergebnis = new byte[byteList.Count];
            for (int i = 0; i < byteList.Count; i++) { ergebnis[i] = byteList[i]; }
            return ergebnis;
        }
    }
}
