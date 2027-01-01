using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class BenchmarkEnvironment
    {
        public BenchmarkEnvironment(IDictionary<string, string> values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            var sorted = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in values)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && pair.Value != null)
                {
                    sorted[pair.Key.Trim()] = pair.Value;
                }
            }

            Values = new ReadOnlyDictionary<string, string>(sorted);
        }

        public ReadOnlyDictionary<string, string> Values { get; }
    }

    /// <summary>
    /// Reflection-based Unity probe. The QA runtime remains engine-independent and compilable outside Unity,
    /// while real Unity execution enriches benchmark reports with device/version information when available.
    /// </summary>
    public static class UnityReflectionBenchmarkProbe
    {
        public static BenchmarkEnvironment Capture()
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["os"] = Environment.OSVersion.VersionString,
                ["clr"] = Environment.Version.ToString(),
                ["processor-count"] = Environment.ProcessorCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["64-bit-process"] = Environment.Is64BitProcess ? "true" : "false"
            };

            TryAddStaticProperties(values, "UnityEngine.Application", "unityVersion", "productName", "platform");
            TryAddStaticProperties(
                values,
                "UnityEngine.SystemInfo",
                "deviceModel",
                "operatingSystem",
                "processorType",
                "processorCount",
                "systemMemorySize",
                "graphicsDeviceName",
                "graphicsMemorySize");

            return new BenchmarkEnvironment(values);
        }

        public static long TryGetTotalAllocatedMemoryBytes()
        {
            Type profilerType = FindUnityType("UnityEngine.Profiling.Profiler");
            if (profilerType == null)
            {
                return -1L;
            }

            MethodInfo method = profilerType.GetMethod("GetTotalAllocatedMemoryLong", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (method == null || method.ReturnType != typeof(long) || method.GetParameters().Length != 0)
            {
                return -1L;
            }

            try
            {
                return (long)method.Invoke(null, null);
            }
            catch (TargetInvocationException)
            {
                return -1L;
            }
            catch (TypeLoadException)
            {
                return -1L;
            }
        }

        private static void TryAddStaticProperties(Dictionary<string, string> values, string typeName, params string[] propertyNames)
        {
            Type type = FindUnityType(typeName);
            if (type == null)
            {
                return;
            }

            for (int i = 0; i < propertyNames.Length; i++)
            {
                PropertyInfo property = type.GetProperty(propertyNames[i], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (property == null)
                {
                    continue;
                }

                try
                {
                    object value = property.GetValue(null, null);
                    if (value != null)
                    {
                        values[typeName + "." + propertyNames[i]] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch (TargetInvocationException)
                {
                    // Individual device properties can fail on some platforms; benchmark capture should continue.
                }
                catch (TypeLoadException)
                {
                    // Same rationale as above.
                }
            }
        }

        private static Type FindUnityType(string fullName)
        {
            Type direct = Type.GetType(fullName + ", UnityEngine.CoreModule", throwOnError: false);
            if (direct != null)
            {
                return direct;
            }

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type candidate = assemblies[i].GetType(fullName, throwOnError: false);
                if (candidate != null)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
