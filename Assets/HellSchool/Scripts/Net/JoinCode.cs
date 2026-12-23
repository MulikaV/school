using System.Net;

namespace HellSchool
{
    /// <summary>
    /// The number a player types to join: the host's address in the local network plus a check digit.
    /// Only digits, so it is easy to dictate and to type on any keyboard. The common home addresses
    /// (192.168.x.y) take 7 digits. An ordinary address such as 10.0.0.5 is accepted too.
    /// Plain C#, no Unity: checked outside of the editor.
    /// </summary>
    public static class JoinCode
    {
        // first digit = kind of address, then the number, padded to a fixed length, then the check digit
        const int HomeLength = 7;
        const int OfficeLength = 10;
        const int AnyLength = 12;

        public static string Encode(IPAddress address)
        {
            byte[] b = address.GetAddressBytes();
            string code;
            if (b[0] == 192 && b[1] == 168) code = "1" + (b[2] * 256 + b[3]).ToString("00000");
            else if (b[0] == 10) code = "2" + (b[1] * 65536 + b[2] * 256 + b[3]).ToString("00000000");
            else code = "3" + (((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3]).ToString("0000000000");
            return code + CheckDigit(code);
        }

        /// <summary>Null when the text is neither a code nor an address.</summary>
        public static IPAddress Decode(string text)
        {
            text = (text ?? "").Trim();
            if (text.IndexOf('.') >= 0)
                return text.Split('.').Length == 4 && IPAddress.TryParse(text, out var typed) ? typed : null;

            text = text.Replace(" ", "").Replace("-", "");
            foreach (char c in text)
                if (c < '0' || c > '9') return null;
            if (text.Length < 2 || text[text.Length - 1] != CheckDigit(text.Substring(0, text.Length - 1))) return null;

            ulong value = 0;
            for (int i = 1; i < text.Length - 1; i++)
            {
                value = value * 10 + (ulong)(text[i] - '0');
                if (value > uint.MaxValue) return null;
            }
            if (text[0] == '1' && text.Length == HomeLength && value <= 0xFFFF)
                return new IPAddress(new byte[] { 192, 168, (byte)(value >> 8), (byte)value });
            if (text[0] == '2' && text.Length == OfficeLength && value <= 0xFFFFFF)
                return new IPAddress(new byte[] { 10, (byte)(value >> 16), (byte)(value >> 8), (byte)value });
            if (text[0] == '3' && text.Length == AnyLength)
                return new IPAddress(new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
            return null;
        }

        // Catches every single wrong digit and most swapped neighbours.
        static char CheckDigit(string digits)
        {
            int sum = 0;
            bool twice = true;
            for (int i = digits.Length - 1; i >= 0; i--)
            {
                int d = digits[i] - '0';
                if (twice) d = d * 2 > 9 ? d * 2 - 9 : d * 2;
                sum += d;
                twice = !twice;
            }
            return (char)('0' + (10 - sum % 10) % 10);
        }
    }
}
