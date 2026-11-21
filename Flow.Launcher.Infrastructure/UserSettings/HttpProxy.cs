using System;
using System.Text.Json.Serialization;

namespace Flow.Launcher.Infrastructure.UserSettings
{
    public enum ProxyMode
    {
        System = 0,
        Direct,
        Manual
    }

    public class HttpProxy
    {
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ProxyMode Mode
        {
            get => _mode;
            set
            {
                _mode = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// Proxy endpoint in the form "host:port", optionally with a scheme prefix:
        /// "http://host:port" (default when omitted), "https://host:port" or "socks5://host:port".
        /// Pasted "user:pass@" userinfo is ignored; use UserName/Password instead.
        /// </summary>
        public string Address
        {
            get => _address;
            set
            {
                _address = value;
                OnPropertyChanged();
            }
        }

        public string UserName
        {
            get => _userName;
            set
            {
                _userName = value;
                OnPropertyChanged();
            }
        }

        public string Password
        {
            get => _password;
            set
            {
                _password = value;
                OnPropertyChanged();
            }
        }

        private ProxyMode _mode = ProxyMode.System;
        private string _address = string.Empty;
        private string _userName;
        private string _password;

        public event Action Changed;

        private void OnPropertyChanged() => Changed?.Invoke();
    }
}
