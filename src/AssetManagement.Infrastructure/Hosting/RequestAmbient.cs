using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Principal;
using System.Threading;

namespace AssetManagement.Infrastructure.Hosting
{
    /// <summary>
    /// Thread-async ambient request state for Application/Infrastructure without System.Web.
    /// ASP.NET Core (or legacy MVC via a thin adapter) sets this per request.
    /// </summary>
    public static class RequestAmbient
    {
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

        public static IDictionary Items
        {
            get { return GetState(create: true).Items; }
        }

        public static IDictionary Session
        {
            get { return GetState(create: true).Session; }
        }

        public static bool HasContext
        {
            get { return CurrentState.Value != null; }
        }

        public static IDisposable Push(AmbientState snapshot)
        {
            var previous = CurrentState.Value;
            CurrentState.Value = snapshot ?? new AmbientState();
            return new Scope(previous);
        }

        public static void Clear()
        {
            CurrentState.Value = null;
        }

        private static AmbientState GetState(bool create)
        {
            var state = CurrentState.Value;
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

            public Scope(AmbientState previous)
            {
                _previous = previous;
            }

            public void Dispose()
            {
                CurrentState.Value = _previous;
            }
        }

        public sealed class AmbientState
        {
            public IPrincipal Principal { get; set; }
            public Uri RequestUrl { get; set; }
            public string ApplicationVirtualPath { get; set; }
            public string UserHostAddress { get; set; }
            public IDictionary Items { get; } = new Dictionary<object, object>();
            public IDictionary Session { get; } = new Dictionary<string, object>();
        }
    }
}