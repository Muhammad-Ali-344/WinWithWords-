using System;

namespace WinWithWords.Multiplayer.SkillzSync
{
    /// <summary>
    /// TLS certificate pinning configuration for connecting to a Skillz Sync Server over SslStream.
    /// Keep development self-signed certificates strictly separate from Sandbox/Production certificates.
    /// </summary>
    public sealed class SkillzSyncTlsConfig
    {
        /// <summary>
        /// Public key hex string of the official Skillz example self-signed dev certificate (CN=Skillz).
        /// For local development & Phase F testing ONLY; replace with generated private cert keys before deployment.
        /// </summary>
        public const string DevExampleTargetHost = "Skillz";

        public const string DevExamplePublicKeyHex =
            "3082020A0282020100AE485773F6C39C87D2A4A5DA82E06EC04E8490F4B5BCF447515B02A68F7F25" +
            "48E2917189893F30E744E92BC84ADA56587D4AC453420AA26AC85A4B9945B061A9300D0E930C0C97" +
            "2968382541CB1FE2FFB3CBA7B515BBF060337B2BD346A2A0EB613E4F3D84BC9C4CB2391F45F61EC9" +
            "9F5C7EB2EED341CE39084FD0F7C15AE56F0A02B30E5E5F53413C69C049493026FD656FAC0446D3A1" +
            "A8E3C159364EAC4693B5A51FBC983015EFE018EB72255CC81AD93E91D5404BD3ABBD964834F34BDD" +
            "D403B674240917F65F99A51096B2496A09EDF69C7278A0467195F537C9B8020FFCCDB19F9E13BFDE" +
            "AF68B001CE4C507D66E8C6AFEEE399D658B3FE16FD23B704BFED9A388D869AF6CEE4D9C4B5B4B006" +
            "640766B2EF504399D2157D4F19BEED5CC18B0F5DFE4D93A15CE7FF4CB9AA160CD62673266F2C6DB5" +
            "F5DAFDE8C5F6CBAA222C1549B96EB1D3398882A5D56EC958622F807F2FE67F2CC7D8AA78639B5981" +
            "EA7451DF69EF95BD1476EF2CFE1B455DEBB12B6926651A4CDB41CDD3B43CFA9AADEADDDF4E57C6BD" +
            "11F292EAE2704FC7995D5D111FECCBDBAF3977A306D1D7B4D225E803C419EEA2252AEB8161A8B69E" +
            "32350CFC03FB06864CA784788DFB47380176ABC0DD8D1643A3A3934946DBDD979E828E32971C6E74" +
            "6C2A81A795F4EB6F9F162421A11F2955EF72EFC08CE9F1F6C12B100EE2FFB06B88AAE18139409726" +
            "F50203010001";

        public string TargetHost { get; }
        public string PinnedPublicKeyHex { get; }

        public SkillzSyncTlsConfig(string targetHost, string pinnedPublicKeyHex)
        {
            if (string.IsNullOrWhiteSpace(targetHost))
                throw new ArgumentException("TargetHost is required for TLS authentication.", nameof(targetHost));

            TargetHost = targetHost.Trim();
            PinnedPublicKeyHex = (pinnedPublicKeyHex ?? string.Empty).Trim();
        }

        public static SkillzSyncTlsConfig CreateDevExample()
        {
            return new SkillzSyncTlsConfig(DevExampleTargetHost, DevExamplePublicKeyHex);
        }
    }

    public sealed class SkillzSyncEndpoint
    {
        public string Host { get; }
        public int Port { get; }
        public SkillzSyncTlsConfig TlsConfig { get; }

        public SkillzSyncEndpoint(string host, int port, SkillzSyncTlsConfig tlsConfig)
        {
            if (string.IsNullOrWhiteSpace(host))
                throw new ArgumentException("Server host is required.", nameof(host));
            if (port <= 0 || port > 65535)
                throw new ArgumentOutOfRangeException(nameof(port), "Port must be between 1 and 65535.");

            Host = host.Trim();
            Port = port;
            TlsConfig = tlsConfig ?? throw new ArgumentNullException(nameof(tlsConfig));
        }

        public static bool TryParse(string endpointString, SkillzSyncTlsConfig tlsConfig, out SkillzSyncEndpoint endpoint)
        {
            endpoint = null;
            if (string.IsNullOrWhiteSpace(endpointString))
                return false;

            string trimmed = endpointString.Trim();
            int colon = trimmed.LastIndexOf(':');
            if (colon <= 0 || colon >= trimmed.Length - 1)
                return false;

            string host = trimmed.Substring(0, colon).Trim();
            string portStr = trimmed.Substring(colon + 1).Trim();
            if (!int.TryParse(portStr, out int port) || port <= 0 || port > 65535)
                return false;

            endpoint = new SkillzSyncEndpoint(host, port, tlsConfig ?? SkillzSyncTlsConfig.CreateDevExample());
            return true;
        }
    }
}
