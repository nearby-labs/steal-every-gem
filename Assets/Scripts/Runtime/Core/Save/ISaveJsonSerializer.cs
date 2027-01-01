#nullable enable

using System;

namespace StealEveryGem.Core.Save
{
    public interface ISaveJsonSerializer
    {
        string Serialize<T>(T value);

        T Deserialize<T>(string json);

        object Deserialize(string json, Type type);
    }

    public sealed class SaveSerializationException : InvalidOperationException
    {
        public SaveSerializationException(string message, Exception innerException) : base(message, innerException)
        {
        }

        public SaveSerializationException(string message) : base(message)
        {
        }
    }
}
