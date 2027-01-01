using System;
using System.Globalization;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Deterministic, engine-independent command envelope consumed by fast-forwardable simulations.
    /// Integration code can map real gameplay commands onto this small shape without exposing QA code to gameplay assemblies.
    /// </summary>
    public readonly struct SimulationCommand : IEquatable<SimulationCommand>
    {
        public SimulationCommand(long tick, string verb, double numericPayload = 0.0, string actorId = null, string textPayload = null)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), "Command ticks cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(verb))
            {
                throw new ArgumentException("A command verb is required.", nameof(verb));
            }

            Tick = tick;
            Verb = verb.Trim();
            NumericPayload = numericPayload;
            ActorId = actorId ?? string.Empty;
            TextPayload = textPayload ?? string.Empty;
        }

        public long Tick { get; }
        public string Verb { get; }
        public double NumericPayload { get; }
        public string ActorId { get; }
        public string TextPayload { get; }

        public bool Equals(SimulationCommand other)
        {
            return Tick == other.Tick
                && NumericPayload.Equals(other.NumericPayload)
                && string.Equals(Verb, other.Verb, StringComparison.Ordinal)
                && string.Equals(ActorId, other.ActorId, StringComparison.Ordinal)
                && string.Equals(TextPayload, other.TextPayload, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is SimulationCommand other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = Tick.GetHashCode();
                hashCode = (hashCode * 397) ^ StringComparer.Ordinal.GetHashCode(Verb);
                hashCode = (hashCode * 397) ^ NumericPayload.GetHashCode();
                hashCode = (hashCode * 397) ^ StringComparer.Ordinal.GetHashCode(ActorId);
                hashCode = (hashCode * 397) ^ StringComparer.Ordinal.GetHashCode(TextPayload);
                return hashCode;
            }
        }

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}:{1}({2}) actor={3} text={4}",
                Tick,
                Verb,
                NumericPayload.ToString("R", CultureInfo.InvariantCulture),
                ActorId,
                TextPayload);
        }
    }
}
