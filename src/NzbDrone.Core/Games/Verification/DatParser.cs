using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace NzbDrone.Core.Games.Verification
{
    public class ParsedDat
    {
        public ParsedDat()
        {
            Roms = new List<DatRom>();
        }

        public string Name { get; set; }
        public string Description { get; set; }
        public string Version { get; set; }
        public string Author { get; set; }
        public string Homepage { get; set; }
        public string Url { get; set; }
        public int GameCount { get; set; }
        public List<DatRom> Roms { get; set; }
    }

    public class DatFormatException : Exception
    {
        public DatFormatException(string message)
            : base(message)
        {
        }
    }

    // Reads the two DAT formats No-Intro, Redump and TOSEC publish: Logiqx XML and the older ClrMamePro text format.
    public static class DatParser
    {
        public static ParsedDat Parse(Stream stream)
        {
            // Sniff the format from the first bytes, then read them again with the rest; the stream need not seek.
            var head = new byte[512];
            var read = 0;
            int n;

            while (read < head.Length && (n = stream.Read(head, read, head.Length - read)) > 0)
            {
                read += n;
            }

            var text = System.Text.Encoding.UTF8.GetString(head, 0, read).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            using var whole = new PrefixedStream(head, read, stream);

            return text.StartsWith('<') ? ParseXml(whole) : ParseClrMamePro(whole);
        }

        private static ParsedDat ParseXml(Stream stream)
        {
            var settings = new XmlReaderSettings
            {
                // DATs carry a DOCTYPE; it is skipped and never fetched, so no external entities are read.
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true
            };

            var dat = new ParsedDat();
            var sawRoot = false;
            string game = null;

            try
            {
                using var reader = XmlReader.Create(stream, settings);

                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }

                    switch (reader.Name)
                    {
                        case "datafile":
                            sawRoot = true;
                            break;
                        case "header":
                            ReadXmlHeader(reader.ReadSubtree(), dat);
                            break;
                        case "game":
                        case "machine":
                            game = reader.GetAttribute("name");
                            dat.GameCount++;
                            break;
                        case "rom":
                        case "disk":
                            if (game != null)
                            {
                                AddRom(dat,
                                       game,
                                       reader.GetAttribute("name"),
                                       reader.GetAttribute("size"),
                                       reader.GetAttribute("crc"),
                                       reader.GetAttribute("md5"),
                                       reader.GetAttribute("sha1"),
                                       reader.GetAttribute("status"));
                            }

                            break;
                    }
                }
            }
            catch (XmlException ex)
            {
                throw new DatFormatException($"Not a readable DAT: {ex.Message}");
            }

            if (!sawRoot)
            {
                throw new DatFormatException("Not a DAT: the XML has no <datafile> element");
            }

            return dat;
        }

        private static readonly HashSet<string> HeaderFields = new() { "name", "description", "version", "author", "homepage", "url" };

        private static void ReadXmlHeader(XmlReader header, ParsedDat dat)
        {
            using (header)
            {
                // Positioned on <header>; read its direct children.
                header.Read();
                header.Read();

                while (!header.EOF && header.Depth >= 1)
                {
                    if (header.NodeType == XmlNodeType.Element && header.Depth == 1 && HeaderFields.Contains(header.Name) && !header.IsEmptyElement)
                    {
                        var name = header.Name;

                        // Moves to the node after the element.
                        SetHeaderField(dat, name, header.ReadElementContentAsString()?.Trim());
                    }
                    else if (header.NodeType == XmlNodeType.Element && header.Depth == 1)
                    {
                        header.Skip();
                    }
                    else
                    {
                        header.Read();
                    }
                }
            }
        }

        private static void SetHeaderField(ParsedDat dat, string name, string value)
        {
            switch (name)
            {
                case "name":
                    dat.Name = value;
                    break;
                case "description":
                    dat.Description = value;
                    break;
                case "version":
                    dat.Version = value;
                    break;
                case "author":
                    dat.Author = value;
                    break;
                case "homepage":
                    dat.Homepage = value;
                    break;
                case "url":
                    dat.Url = value;
                    break;
            }
        }

        // clrmamepro ( name "..." ) game ( name "..." rom ( name "x" size 1 crc ABCD md5 ... sha1 ... ) )
        private static ParsedDat ParseClrMamePro(Stream stream)
        {
            var dat = new ParsedDat();
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var tokens = new ClrMameProTokenizer(reader);

            var sawBlock = false;

            while (tokens.Next(out var token, out var quoted))
            {
                if (quoted)
                {
                    continue;
                }

                var block = token.ToLowerInvariant();

                if (!tokens.Next(out var open, out _) || open != "(")
                {
                    throw new DatFormatException($"Not a DAT: expected '(' after '{token}'");
                }

                sawBlock = true;

                switch (block)
                {
                    case "clrmamepro":
                        foreach (var (key, value) in ReadPairs(tokens))
                        {
                            SetHeaderField(dat, key, value);
                        }

                        break;
                    case "game":
                    case "machine":
                    case "resource":
                        ReadGame(tokens, dat);
                        break;
                    default:
                        SkipBlock(tokens);
                        break;
                }
            }

            if (!sawBlock)
            {
                throw new DatFormatException("Not a DAT: no clrmamepro or game blocks found");
            }

            return dat;
        }

        private static void ReadGame(ClrMameProTokenizer tokens, ParsedDat dat)
        {
            string game = null;
            var roms = new List<Dictionary<string, string>>();

            while (tokens.Next(out var token, out var quoted))
            {
                if (token == ")" && !quoted)
                {
                    break;
                }

                var key = token.ToLowerInvariant();

                if (!tokens.Next(out var value, out var valueQuoted))
                {
                    break;
                }

                if (value == "(" && !valueQuoted)
                {
                    if (key == "rom" || key == "disk")
                    {
                        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                        foreach (var (k, v) in ReadPairs(tokens))
                        {
                            fields[k] = v;
                        }

                        roms.Add(fields);
                    }
                    else
                    {
                        SkipBlock(tokens);
                    }

                    continue;
                }

                if (key == "name")
                {
                    game = value;
                }
            }

            if (game == null)
            {
                return;
            }

            dat.GameCount++;

            foreach (var rom in roms)
            {
                AddRom(dat, game, Get(rom, "name"), Get(rom, "size"), Get(rom, "crc"), Get(rom, "md5"), Get(rom, "sha1"), Get(rom, "flags") ?? Get(rom, "status"));
            }
        }

        private static string Get(Dictionary<string, string> values, string key) => values.TryGetValue(key, out var value) ? value : null;

        private static IEnumerable<(string Key, string Value)> ReadPairs(ClrMameProTokenizer tokens)
        {
            while (tokens.Next(out var key, out var quoted))
            {
                if (key == ")" && !quoted)
                {
                    yield break;
                }

                if (!tokens.Next(out var value, out var valueQuoted))
                {
                    yield break;
                }

                if (value == "(" && !valueQuoted)
                {
                    SkipBlock(tokens);
                    continue;
                }

                yield return (key.ToLowerInvariant(), value);
            }
        }

        private static void SkipBlock(ClrMameProTokenizer tokens)
        {
            var depth = 1;

            while (depth > 0 && tokens.Next(out var token, out var quoted))
            {
                if (quoted)
                {
                    continue;
                }

                if (token == "(")
                {
                    depth++;
                }
                else if (token == ")")
                {
                    depth--;
                }
            }
        }

        private static void AddRom(ParsedDat dat, string game, string name, string size, string crc, string md5, string sha1, string status)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            long.TryParse(size, out var bytes);

            dat.Roms.Add(new DatRom
            {
                GameName = game,
                Name = name,
                Size = bytes,
                Crc32 = Hash(crc, 8),
                Md5 = Hash(md5, 32),
                Sha1 = Hash(sha1, 40),
                Status = status?.ToLowerInvariant() switch
                {
                    "baddump" => DatRomStatus.BadDump,
                    "nodump" => DatRomStatus.NoDump,
                    "verified" => DatRomStatus.Verified,
                    _ => DatRomStatus.Good
                }
            });
        }

        // Lower-case hex of the expected length; anything else is treated as missing.
        private static string Hash(string value, int length)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            value = value.Trim().ToLowerInvariant();

            if (value.Length != length)
            {
                return null;
            }

            foreach (var c in value)
            {
                if (!Uri.IsHexDigit(c))
                {
                    return null;
                }
            }

            return value;
        }

        private sealed class ClrMameProTokenizer
        {
            private readonly TextReader _reader;

            public ClrMameProTokenizer(TextReader reader)
            {
                _reader = reader;
            }

            public bool Next(out string token, out bool quoted)
            {
                token = null;
                quoted = false;

                int c;

                do
                {
                    c = _reader.Read();
                }
                while (c != -1 && char.IsWhiteSpace((char)c));

                if (c == -1)
                {
                    return false;
                }

                if (c == '(' || c == ')')
                {
                    token = ((char)c).ToString();
                    return true;
                }

                var builder = new StringBuilder();

                if (c == '"')
                {
                    quoted = true;

                    while ((c = _reader.Read()) != -1 && c != '"')
                    {
                        builder.Append((char)c);
                    }

                    token = builder.ToString();
                    return true;
                }

                builder.Append((char)c);

                while ((c = _reader.Peek()) != -1 && !char.IsWhiteSpace((char)c) && c != '(' && c != ')')
                {
                    builder.Append((char)_reader.Read());
                }

                token = builder.ToString();
                return true;
            }
        }
    }
}
