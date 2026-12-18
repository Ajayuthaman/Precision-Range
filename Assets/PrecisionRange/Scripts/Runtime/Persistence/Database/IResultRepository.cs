using System;

namespace PrecisionRange.Persistence
{
    /// <summary>Stores session results somewhere outside the game. Called from a background thread.</summary>
    public interface IResultRepository
    {
        /// <summary>Saves the session and its shots. Saving the same session again replaces it.</summary>
        /// <exception cref="ResultSaveException">The results could not be saved.</exception>
        void Save(SessionResult result);
    }

    /// <summary>A save that failed for a known reason, with a short message fit for the interface.</summary>
    public sealed class ResultSaveException : Exception
    {
        public ResultSaveException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
