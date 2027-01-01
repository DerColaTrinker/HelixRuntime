// Eine HTTP-Antwort: Status, Kopfzeilen und Körper (roh und als Text).
using System.Collections;

namespace System.Net.Http
{
    public class HttpResponse
    {
        private int statusCode;
        private string reasonPhrase;
        private Dictionary<string, string> headers;
        private byte[] bodyBytes;

        public HttpResponse(int statusCode, string reasonPhrase, Dictionary<string, string> headers, byte[] bodyBytes)
        {
            this.statusCode = statusCode;
            this.reasonPhrase = reasonPhrase;
            this.headers = headers;
            this.bodyBytes = bodyBytes;
        }

        /// Der Status-Code (200, 404, ...).
        public int StatusCode
        {
            get { return this.statusCode; }
        }

        /// Der Grundtext der Statuszeile ("OK", "Not Found", ...).
        public string ReasonPhrase
        {
            get { return this.reasonPhrase; }
        }

        /// Eine Kopfzeile (Name klein geschrieben); "" wenn nicht vorhanden.
        public string GetHeader(string name)
        {
            name = name.ToLower();
            return this.headers.ContainsKey(name) ? this.headers[name] : "";
        }

        /// Der Körper als Text (UTF-8 dekodiert).
        public string Body
        {
            get { return HttpResponse.DecodeUtf8(this.bodyBytes); }
        }

        /// Der rohe Körper (z. B. für Binärinhalte).
        public byte[] BodyBytes
        {
            get { return this.bodyBytes; }
        }

        // Dekodiert UTF-8 (1–3 Bytes pro Zeichen, wie im Textleser der BCL;
        // ungültige Sequenzen werden zu '?').
        private static string DecodeUtf8(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < bytes.Length)
            {
                int b = bytes[i];
                if (b < 0x80)
                {
                    sb.Append((char)b);
                    i = i + 1;
                }
                else if ((b & 0xE0) == 0xC0 && i + 1 < bytes.Length)
                {
                    sb.Append((char)(((b & 0x1F) << 6) | (bytes[i + 1] & 0x3F)));
                    i = i + 2;
                }
                else if ((b & 0xF0) == 0xE0 && i + 2 < bytes.Length)
                {
                    sb.Append((char)(((b & 0x0F) << 12) | ((bytes[i + 1] & 0x3F) << 6) | (bytes[i + 2] & 0x3F)));
                    i = i + 3;
                }
                else
                {
                    sb.Append('?');
                    i = i + 1;
                }
            }
            return sb.ToString();
        }
    }
}
