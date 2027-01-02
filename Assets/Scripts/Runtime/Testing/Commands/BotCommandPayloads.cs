#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Data;

namespace StealEveryGem.Testing.Commands
{
    public static class SimulationCommandPayloads
    {
        public static T DeserializeOrDefault<T>(ISaveJsonSerializer serializer, string json) where T : class, new()
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return string.IsNullOrWhiteSpace(json) ? new T() : serializer.Deserialize<T>(json);
        }

        public static void RequireEnum<TEnum>(TEnum value, string name) where TEnum : struct
        {
            if (!Enum.IsDefined(typeof(TEnum), value))
            {
                throw new ArgumentOutOfRangeException(name, "Value is not a defined " + typeof(TEnum).Name + ".");
            }
        }

        public static void RequirePlayerIndex(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index must be in the supported 0-3 range.");
            }
        }

        public static void RequireFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            }
        }

        public static void RequireFinite(double value, string name)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            }
        }
    }

    [Serializable]
    public sealed class EmptyCommandPayload
    {
    }

    [Serializable]
    public sealed class ExcavateToBagPayload
    {
        public ChamberId Chamber = ChamberId.Vault;
        public int X;
        public int Y;
        public int Z;
        public float Radius = 1.0f;
        public long MaxCount = 1;
        public ExcavationMode Mode = ExcavationMode.Surface;
        public ExcavationSourceKind SourceKind = ExcavationSourceKind.SimulationCommand;
        public int PlayerIndex;
        public ToolId Tool = ToolId.BareHands;
        public GemId PreferredGem = GemId.None;
        public long InitialBagCapacity = -1;

        public void Validate()
        {
            SimulationCommandPayloads.RequireEnum(Chamber, nameof(Chamber));
            SimulationCommandPayloads.RequireEnum(Mode, nameof(Mode));
            SimulationCommandPayloads.RequireEnum(SourceKind, nameof(SourceKind));
            SimulationCommandPayloads.RequireEnum(Tool, nameof(Tool));
            SimulationCommandPayloads.RequireEnum(PreferredGem, nameof(PreferredGem));
            SimulationCommandPayloads.RequirePlayerIndex(PlayerIndex);
            SimulationCommandPayloads.RequireFinite(Radius, nameof(Radius));
            if (Radius < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(Radius), "Radius must be non-negative.");
            }

            if (MaxCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxCount), "MaxCount must be positive.");
            }
        }

        public GemExcavationRequest ToRequest(long maxCount)
        {
            return new GemExcavationRequest(
                new GemChunkCoordinate(Chamber, X, Y, Z),
                Radius,
                maxCount,
                Mode,
                SourceKind,
                PlayerIndex,
                Tool,
                PreferredGem);
        }
    }

    [Serializable]
    public sealed class PlayerOnlyPayload
    {
        public int PlayerIndex;

        public void Validate()
        {
            SimulationCommandPayloads.RequirePlayerIndex(PlayerIndex);
        }
    }

    [Serializable]
    public sealed class PurchaseCommandPayload
    {
        public string OfferId = string.Empty;
        public int PlayerIndex;

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(OfferId))
            {
                throw new ArgumentException("OfferId is required.", nameof(OfferId));
            }

            SimulationCommandPayloads.RequirePlayerIndex(PlayerIndex);
        }
    }

    [Serializable]
    public sealed class MachineCommandPayload
    {
        public MachineKind Kind = MachineKind.TubePort;
        public ChamberId Chamber = ChamberId.Vault;
        public int MachineIndex;
        public MachineCommandType Command = MachineCommandType.Enable;
        public int IntPayload;
        public float FloatPayload;

        public void Validate()
        {
            SimulationCommandPayloads.RequireEnum(Kind, nameof(Kind));
            SimulationCommandPayloads.RequireEnum(Chamber, nameof(Chamber));
            SimulationCommandPayloads.RequireEnum(Command, nameof(Command));
            SimulationCommandPayloads.RequireFinite(FloatPayload, nameof(FloatPayload));
            if (MachineIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MachineIndex), "Machine index must be non-negative.");
            }
        }

        public MachineCommand ToCommand()
        {
            return new MachineCommand(new MachineInstanceId(Kind, Chamber, MachineIndex), Command, IntPayload, FloatPayload);
        }
    }

    [Serializable]
    public sealed class ToolCommandPayload
    {
        public int PlayerIndex;
        public ToolId Tool = ToolId.BareHands;

        public void Validate()
        {
            SimulationCommandPayloads.RequirePlayerIndex(PlayerIndex);
            SimulationCommandPayloads.RequireEnum(Tool, nameof(Tool));
            if (Tool == ToolId.None)
            {
                throw new ArgumentOutOfRangeException(nameof(Tool), "A concrete tool is required.");
            }
        }
    }

    [Serializable]
    public sealed class SaveGameCommandPayload
    {
        public string SlotId = "qa-slot";
        public string DisplayName = "QA Slot";

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(SlotId))
            {
                throw new ArgumentException("SlotId is required.", nameof(SlotId));
            }
        }
    }

    [Serializable]
    public sealed class TimeScaleCommandPayload
    {
        public double TimeScale = 1.0;

        public void Validate()
        {
            SimulationCommandPayloads.RequireFinite(TimeScale, nameof(TimeScale));
            if (TimeScale < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(TimeScale), "Time scale must be non-negative.");
            }
        }
    }

    [Serializable]
    public sealed class MarkerCommandPayload
    {
        public string Marker = string.Empty;
        public string Details = string.Empty;
    }

    [Serializable]
    public sealed class PresentationProbePayload
    {
        public string ProbeId = "qa-presentation-probe";
        public float Volume = 0.5f;
        public float Scale = 1.0f;
        public float Intensity = 1.0f;

        public void Validate()
        {
            SimulationCommandPayloads.RequireFinite(Volume, nameof(Volume));
            SimulationCommandPayloads.RequireFinite(Scale, nameof(Scale));
            SimulationCommandPayloads.RequireFinite(Intensity, nameof(Intensity));
        }
    }
}
