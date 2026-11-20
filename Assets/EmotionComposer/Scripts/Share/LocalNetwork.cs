using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace EmotionComposer.Share
{
    /// <summary>
    /// このPCの、同じWi-Fi/LAN のスマホから届くIPアドレスを探す。
    /// 仮想アダプタ(Hyper-V, VirtualBox, VMware, VPN など)は避け、
    /// ゲートウェイを持つ実際のネットワークを優先する。
    /// </summary>
    public static class LocalNetwork
    {
        private static readonly string[] VirtualWords =
        {
            "virtual", "vmware", "virtualbox", "hyper-v", "vethernet", "loopback", "bluetooth",
            "tap-", "tunnel", "vpn", "wsl", "docker", "pseudo", "npcap",
        };

        public readonly struct Candidate
        {
            public readonly IPAddress Address;
            public readonly string InterfaceName;
            public readonly int Score;

            public Candidate(IPAddress address, string interfaceName, int score)
            {
                Address = address;
                InterfaceName = interfaceName;
                Score = score;
            }

            public override string ToString() => $"{Address} ({InterfaceName}, score {Score})";
        }

        /// <summary>候補を良い順に返す(ログ・確認用)</summary>
        public static List<Candidate> FindCandidates()
        {
            var list = new List<Candidate>();
            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch (Exception)
            {
                return list;
            }

            foreach (var ni in interfaces)
            {
                try
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    var props = ni.GetIPProperties();

                    bool hasGateway = false;
                    foreach (var g in props.GatewayAddresses)
                    {
                        if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) hasGateway = true;
                    }

                    string label = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    bool isVirtual = false;
                    foreach (string w in VirtualWords) if (label.Contains(w)) isVirtual = true;

                    foreach (var ua in props.UnicastAddresses)
                    {
                        var ip = ua.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                        byte[] b = ip.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue; // 自動割り当て(つながっていない)

                        int score = 0;
                        if (hasGateway) score += 100;
                        if (!isVirtual) score += 50;
                        if (IsPrivate(b)) score += 20;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 5;
                        list.Add(new Candidate(ip, ni.Name, score));
                    }
                }
                catch (Exception)
                {
                    // 情報が取れないアダプタは飛ばす
                }
            }
            list.Sort((a, c) => c.Score.CompareTo(a.Score));
            return list;
        }

        /// <summary>一番よさそうなアドレス。見つからなければ null。</summary>
        public static IPAddress FindLanAddress()
        {
            var list = FindCandidates();
            if (list.Count > 0) return list[0].Address;

            // 予備:外向きの経路から自分のアドレスを調べる(UDP なので実際には送信しない)
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPAddress(new byte[] { 192, 0, 2, 1 }), 9);
                    if (s.LocalEndPoint is IPEndPoint ep && !IPAddress.IsLoopback(ep.Address)) return ep.Address;
                }
            }
            catch (Exception)
            {
                // ネットワークなし
            }
            return null;
        }

        private static bool IsPrivate(byte[] b) =>
            b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }
}
