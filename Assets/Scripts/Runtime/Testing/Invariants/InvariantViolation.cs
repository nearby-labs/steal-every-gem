#nullable enable

using System;

namespace StealEveryGem.Testing.Invariants
{
    [Serializable]
    public sealed class InvariantViolation
    {
        public string Code = string.Empty;
        public string System = string.Empty;
        public string ObjectId = string.Empty;
        public string Message = string.Empty;

        public InvariantViolation()
        {
        }

        public InvariantViolation(string code, string system, string objectId, string message)
        {
            Code = code ?? string.Empty;
            System = system ?? string.Empty;
            ObjectId = objectId ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public override string ToString()
        {
            return string.IsNullOrEmpty(ObjectId)
                ? "[" + Code + "] " + System + ": " + Message
                : "[" + Code + "] " + System + "/" + ObjectId + ": " + Message;
        }
    }

    [Serializable]
    public sealed class InvariantValidationReport
    {
        public int SchemaVersion = 1;
        public bool Passed;
        public InvariantViolation[] Violations = Array.Empty<InvariantViolation>();
        public string FirstViolation = string.Empty;
    }
}
