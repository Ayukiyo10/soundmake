using System;
using System.Diagnostics;
using System.IO;
using EmotionComposer.Share;

namespace EmotionComposer.Music.Playback
{
    /// <summary>
    /// cloudflared の Quick Tunnel を起動して、PC内のサーバーをインターネットに公開する。
    /// ・アカウント不要。起動のたびに https://○○.trycloudflare.com の URL が発行される
    /// ・URL はログ(標準エラー)から読み取る。読み取りは別スレッドなので、値は Url から取り出す
    /// ・ゲームが異常終了して cloudflared が残った場合に備え、次の起動時に前回のものを終了する
    /// </summary>
    public sealed class QuickTunnel : IDisposable
    {
        private readonly string _exe;
        private readonly int _port;
        private readonly string _protocol;
        private Process _proc;
        private volatile string _url;
        private volatile string _lastError;
        private volatile bool _exited;

        public string Url => _url;
        public bool Exited => _exited;
        public string LastError => _lastError;

        private static string PidFile => Path.Combine(Path.GetTempPath(), "EmotionComposer_cloudflared.pid");

        public QuickTunnel(string exePath, int localPort, string protocol)
        {
            _exe = exePath;
            _port = localPort;
            _protocol = string.IsNullOrWhiteSpace(protocol) ? "auto" : protocol.Trim();
        }

        public bool Start(out string error)
        {
            _url = null;
            _exited = false;
            try
            {
                var psi = new ProcessStartInfo(_exe,
                    $"tunnel --no-autoupdate --protocol {_protocol} --url http://127.0.0.1:{_port}")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    WorkingDirectory = Path.GetDirectoryName(_exe) ?? "",
                };
                _proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _proc.OutputDataReceived += OnLine;
                _proc.ErrorDataReceived += OnLine;
                _proc.Exited += (s, e) => _exited = true;
                _proc.Start();
                _proc.BeginOutputReadLine();
                _proc.BeginErrorReadLine();
                try { File.WriteAllText(PidFile, _proc.Id.ToString()); } catch { /* 記録できなくても動作は続ける */ }
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                _exited = true;
                return false;
            }
        }

        private void OnLine(object sender, DataReceivedEventArgs e)
        {
            string line = e.Data;
            if (line == null) return;
            if (TunnelUrl.TryFind(line, out string url)) _url = url;
            else if (line.Contains(" ERR ") || line.Contains("failed")) _lastError = line;
        }

        public void Dispose()
        {
            try
            {
                if (_proc != null && !_proc.HasExited) _proc.Kill();
            }
            catch { /* すでに終わっている */ }
            _proc?.Dispose();
            _proc = null;
            try { if (File.Exists(PidFile)) File.Delete(PidFile); } catch { }
        }

        /// <summary>前回のゲームが残した cloudflared があれば終了する。</summary>
        public static void KillStale()
        {
            try
            {
                if (!File.Exists(PidFile)) return;
                if (int.TryParse(File.ReadAllText(PidFile).Trim(), out int pid))
                {
                    try
                    {
                        var p = Process.GetProcessById(pid);
                        if (p.ProcessName.StartsWith("cloudflared", StringComparison.OrdinalIgnoreCase) && !p.HasExited) p.Kill();
                    }
                    catch { /* もう終わっている */ }
                }
                File.Delete(PidFile);
            }
            catch { }
        }
    }
}
