using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Principal;
using System.Threading;

namespace AssetManagement.Infrastructure.Hosting
{
    /// <summary>
    /// Thread-async ambient request state for Application/Infrastructure without System.Web.
    /// Host middleware (ASP.NET Core migration PRs 4/5) must call <see cref="Push"/> at request start
    /// and <see cref="Clear"/> or dispose the returned scope at request end.
    /// </summary>
    public static class RequestAmbient
    {
        /// <summary>Items key: resolved tenant organization id for the route (Web: <c>TenantContextKeys.OrganizationId</c>).</summary>
        public const string ItemsKeyTenantContext = "TenantContext";

        /// <summary>Items key: authenticated user's home organization (platform / cross-tenant checks).</summary>
        public const string ItemsKeyAuthenticatedOrganizationId = "AuthenticatedOrganizationId";

        /// <summary>Session key: platform admin impersonation target organization id.</summary>
        public const string SessionKeyImpersonatedOrganizationId = "ImpersonatedOrganizationId";

        /// <summary>Session key: human-readable impersonation audit reason.</summary>
        public const string SessionKeyImpersonationReason = "ImpersonationReason";

        private static readonly AsyncLocal<AmbientState> CurrentState = new AsyncLocal<AmbientState>();

        public static IPrincipal Principal
        {
            get { return GetState(create: false)?.Principal; }
            set
            {
                var state = GetState(create: true);
                state.Principal = value;
            }
        }

        public static Uri RequestUrl
        {
            get { return GetState(create: false)?.RequestUrl; }
            set
            {
                var state = GetState(create: true);
                state.RequestUrl = value;
            }
        }

        public static string ApplicationVirtualPath
        {
            get { return GetState(create: false)?.ApplicationVirtualPath; }
            set
            {
                var state = GetState(create: true);
                state.ApplicationVirtualPath = value;
            }
        }

        public static string UserHostAddress
        {
            get { return GetState(create: false)?.UserHostAddress; }
            set
            {
                var state = GetState(create: true);
                state.UserHostAddress = value;
            }
        }

        /// <summary>Request items bag; null when no ambient context (does not create state).</summary>
        public static IDictionary Items
        {
            get
            {
                var state = GetState(create: false);
                return state == null ? null : state.Items;
            }
        }

        /// <summary>Request session bag; null when no ambient context (does not create state).</summary>
        public static IDictionary Session
        {
            get
            {
                var state = GetState(create: false);
                return state == null ? null : state.Session;
            }
        }

        public static bool HasContext
        {
            get
            {
                var state = CurrentState.Value;
                return state != null && state.IsValid;
            }
        }

        public static IDisposable Push(AmbientState snapshot)
        {
            var previous = CurrentState.Value;
            CurrentState.Value = snapshot ?? new AmbientState();
            return new Scope(previous);
        }

        public static void Clear()
        {
            var state = CurrentState.Value;
            if (state != null)
            {
                state.Invalidate();
            }

            CurrentState.Value = null;
        }

        private static AmbientState GetState(bool create)
        {
            var state = CurrentState.Value;
            if (state != null && !state.IsValid)
            {
                CurrentState.Value = null;
                state = null;
            }

            if (state == null && create)
            {
                state = new AmbientState();
                CurrentState.Value = state;
            }

            return state;
        }

        private sealed class Scope : IDisposable
        {
            private readonly AmbientState _previous;
            private bool _disposed;

            public Scope(AmbientState previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                var current = CurrentState.Value;
                if (current != null)
                {
                    current.Invalidate();
                }

                CurrentState.Value = _previous;
            }
        }

        public sealed class AmbientState
        {
            private int _isValid = 1;

            public bool IsValid
            {
                get { return Volatile.Read(ref _isValid) != 0; }
            }

            internal void Invalidate()
            {
                Interlocked.Exchange(ref _isValid, 0);
            }

            public IPrincipal Principal { get; set; }
            public Uri RequestUrl { get; set; }
            public string ApplicationVirtualPath { get; set; }
            public string UserHostAddress { get; set; }
            public IDictionary Items { get; } = new Dictionary<object, object>();
            public IDictionary Session { get; } = new Dictionary<string, object>();
        }
    }
}