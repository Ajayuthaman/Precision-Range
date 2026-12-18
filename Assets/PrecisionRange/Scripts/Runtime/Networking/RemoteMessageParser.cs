using System;
using System.Text;

namespace PrecisionRange.Networking
{
    /// <summary>
    /// Parses the text protocol used by the UDP listener: <c>PR1;COMMAND</c> or <c>PR1;NOTE;text</c>.
    /// The prefix and command are not case-sensitive; surrounding whitespace and a trailing newline are ignored.
    /// </summary>
    public static class RemoteMessageParser
    {
        public const string Prefix = "PR1";
        public const int MaxMessageBytes = 512;
        public const int MaxNoteLength = 200;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        public static ParseResult Parse(byte[] data, int length)
        {
            if (data == null || length <= 0)
            {
                return ParseResult.Fail("empty message");
            }

            if (length > MaxMessageBytes)
            {
                return ParseResult.Fail($"message too long ({length} bytes, limit {MaxMessageBytes})");
            }

            string text;
            try
            {
                text = StrictUtf8.GetString(data, 0, Math.Min(length, data.Length));
            }
            catch (DecoderFallbackException)
            {
                return ParseResult.Fail("not valid UTF-8 text");
            }

            return Parse(text);
        }

        public static ParseResult Parse(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return ParseResult.Fail("empty message");
            }

            // The note text may itself contain ';', so split into at most three parts.
            string[] parts = message.Trim().Split(new[] { ';' }, 3);
            if (!string.Equals(parts[0].Trim(), Prefix, StringComparison.OrdinalIgnoreCase))
            {
                return ParseResult.Fail($"missing '{Prefix};' prefix");
            }

            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[1]))
            {
                return ParseResult.Fail("missing command");
            }

            string command = parts[1].Trim().ToUpperInvariant();
            string argument = parts.Length > 2 ? parts[2] : null;

            switch (command)
            {
                case "START":
                    return NoArgument(RemoteCommandType.Start, argument);
                case "PAUSE":
                    return NoArgument(RemoteCommandType.Pause, argument);
                case "RESUME":
                    return NoArgument(RemoteCommandType.Resume, argument);
                case "END":
                    return NoArgument(RemoteCommandType.End, argument);
                case "PING":
                    return NoArgument(RemoteCommandType.Ping, argument);
                case "NOTE":
                    return Note(argument);
                default:
                    return ParseResult.Fail($"unknown command '{Shorten(command)}'");
            }
        }

        private static ParseResult NoArgument(RemoteCommandType type, string argument)
        {
            return string.IsNullOrWhiteSpace(argument)
                ? ParseResult.Ok(new RemoteCommand(type, null))
                : ParseResult.Fail($"{type.ToString().ToUpperInvariant()} takes no text");
        }

        private static ParseResult Note(string argument)
        {
            string text = Clean(argument);
            if (text.Length == 0)
            {
                return ParseResult.Fail("NOTE needs text, for example PR1;NOTE;wind picking up");
            }

            if (text.Length > MaxNoteLength)
            {
                return ParseResult.Fail($"note too long ({text.Length} characters, limit {MaxNoteLength})");
            }

            return ParseResult.Ok(new RemoteCommand(RemoteCommandType.Note, text));
        }

        // Control characters are dropped and rich-text brackets neutralised so a note cannot restyle the interface.
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (char.IsControl(c))
                {
                    continue;
                }

                builder.Append(c == '<' ? '(' : c == '>' ? ')' : c);
            }

            return builder.ToString().Trim();
        }

        private static string Shorten(string text) => text.Length <= 16 ? text : text.Substring(0, 16) + "...";
    }
}
