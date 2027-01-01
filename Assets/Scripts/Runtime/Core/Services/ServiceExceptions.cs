#nullable enable

using System;

namespace StealEveryGem.Core.Services
{
    public sealed class ServiceRegistrationException : InvalidOperationException
    {
        public ServiceRegistrationException(string message) : base(message)
        {
        }

        public ServiceRegistrationException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }

    public sealed class ServiceResolutionException : InvalidOperationException
    {
        public ServiceResolutionException(string message) : base(message)
        {
        }

        public ServiceResolutionException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
