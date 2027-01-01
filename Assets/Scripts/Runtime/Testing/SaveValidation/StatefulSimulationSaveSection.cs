#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Testing.SaveValidation
{
    /// <summary>
    /// Test-composition bridge that exposes any IStatefulSimulation service as a versioned save section without
    /// changing gameplay lane classes. Production lanes should normally own first-class save sections; this adapter
    /// exists so QA can validate round-trips and integration gaps before those sections land.
    /// </summary>
    public sealed class StatefulSimulationSaveSection<TService, TState> : ISaveSectionSource
        where TService : class, IStatefulSimulation<TState>
    {
        private readonly IServiceResolver _services;
        private readonly int _serviceIndex;

        public StatefulSimulationSaveSection(IServiceResolver services, string saveSectionKey, int saveSectionVersion, int serviceIndex = 0)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            if (!SaveNaming.IsValidSectionKey(saveSectionKey))
            {
                throw new ArgumentException("Save section key is invalid.", nameof(saveSectionKey));
            }

            if (saveSectionVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(saveSectionVersion));
            }

            if (serviceIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(serviceIndex));
            }

            SaveSectionKey = saveSectionKey;
            SaveSectionVersion = saveSectionVersion;
            _serviceIndex = serviceIndex;
        }

        public string SaveSectionKey { get; }

        public int SaveSectionVersion { get; }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(ResolveService().CaptureState());
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SaveSectionVersion)
            {
                throw new InvalidOperationException("Save section '" + SaveSectionKey + "' was restored at unmigrated version " + version + ".");
            }

            TState state = serializer.Deserialize<TState>(json);
            ResolveService().RestoreState(state);
        }

        private TService ResolveService()
        {
            IReadOnlyList<TService> services = _services.ResolveAll<TService>();
            if (_serviceIndex >= services.Count)
            {
                throw new InvalidOperationException(
                    "Save section '" + SaveSectionKey + "' requires " + typeof(TService).FullName + " registration index " + _serviceIndex +
                    " but only " + services.Count + " registration(s) exist.");
            }

            return services[_serviceIndex];
        }
    }
}
