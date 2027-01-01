#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// JSON serializer backed by Unity JsonUtility. Section payloads should therefore use concrete serializable DTOs
    /// with public fields rather than polymorphic object graphs.
    /// </summary>
    public sealed class UnityJsonSaveSerializer : ISaveJsonSerializer
    {
        private readonly bool _prettyPrint;

        public UnityJsonSaveSerializer(bool prettyPrint = false)
        {
            _prettyPrint = prettyPrint;
        }

        public string Serialize<T>(T value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            try
            {
                return JsonUtility.ToJson(value, _prettyPrint);
            }
            catch (Exception ex)
            {
                throw new SaveSerializationException($"Failed to serialize {typeof(T).FullName} as JSON.", ex);
            }
        }

        public T Deserialize<T>(string json)
        {
            object? value = Deserialize(json, typeof(T));
            if (value is T typed)
            {
                return typed;
            }

            throw new SaveSerializationException($"JSON did not produce {typeof(T).FullName}.");
        }

        public object Deserialize(string json, Type type)
        {
            if (string.IsNullOrEmpty(json))
            {
                throw new ArgumentException("JSON must not be null or empty.", nameof(json));
            }

            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            try
            {
                object? value = JsonUtility.FromJson(json, type);
                if (value == null)
                {
                    throw new SaveSerializationException($"JSON did not produce {type.FullName}.");
                }

                return value;
            }
            catch (SaveSerializationException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new SaveSerializationException($"Failed to deserialize {type.FullName} from JSON.", ex);
            }
        }
    }
}
