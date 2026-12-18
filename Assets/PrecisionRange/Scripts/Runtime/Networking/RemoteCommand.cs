using System;

namespace PrecisionRange.Networking
{
    public enum RemoteCommandType
    {
        Start,
        Pause,
        Resume,
        End,
        Ping,
        Note,
    }

    /// <summary>A command received over UDP, already validated.</summary>
    public sealed class RemoteCommand
    {
        public RemoteCommand(RemoteCommandType type, string text)
        {
            Type = type;
            Text = text ?? string.Empty;
        }

        public RemoteCommandType Type { get; }

        /// <summary>The note text for <see cref="RemoteCommandType.Note"/>; empty otherwise.</summary>
        public string Text { get; }
    }

    public sealed class ParseResult
    {
        private ParseResult(RemoteCommand command, string error)
        {
            Command = command;
            Error = error;
        }

        public bool Success => Command != null;

        public RemoteCommand Command { get; }

        /// <summary>Why the message was rejected; null when it parsed.</summary>
        public string Error { get; }

        public static ParseResult Ok(RemoteCommand command) => new ParseResult(command ?? throw new ArgumentNullException(nameof(command)), null);

        public static ParseResult Fail(string error) => new ParseResult(null, error);
    }
}
