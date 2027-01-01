using System;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class InvariantViolation
    {
        public InvariantViolation(string code, string path, string message)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("A violation code is required.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(message))
            {
                throw new ArgumentException("A violation message is required.", nameof(message));
            }

            Code = code.Trim();
            Path = path ?? string.Empty;
            Message = message.Trim();
        }

        public string Code { get; }
        public string Path { get; }
        public string Message { get; }

        public override string ToString()
        {
            return string.IsNullOrEmpty(Path) ? Code + ": " + Message : Code + " at " + Path + ": " + Message;
        }
    }
}
