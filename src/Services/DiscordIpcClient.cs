using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;
using XRPC.Models;

namespace XRPC.Services
{
    public sealed class DiscordIpcClient : IDisposable
    {
        private const int OpHandshake = 0;
        private const int OpFrame = 1;
        private const int OpClose = 2;
        private const int OpPing = 3;
        private const int OpPong = 4;

        private readonly object _ioLock = new object();
        private NamedPipeClientStream _pipe;
        private string _connectedClientId = "";

        public bool IsConnected { get; private set; }
        public int PipeIndex { get; private set; }
        public string ConnectedUsername { get; private set; }

        public DiscordIpcClient()
        {
            PipeIndex = -1;
            ConnectedUsername = "";
        }

        public bool Connect(string clientId, out string errorMessage)
        {
            errorMessage = "";
            if (string.IsNullOrWhiteSpace(clientId))
            {
                errorMessage = "Client ID (Application ID) boş olamaz.";
                return false;
            }

            string cleanId = clientId.Trim();

            lock (_ioLock)
            {
                DisconnectInternal();
                Logger.Info("Discord IPC kanalları (0-9) taranıyor...");

                for (int i = 0; i < 10; i++)
                {
                    NamedPipeClientStream candidate = null;
                    try
                    {
                        candidate = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut);
                        candidate.Connect(250);

                        string handshakePayload = string.Format("{{\"v\":1,\"client_id\":\"{0}\"}}", cleanId);
                        WriteFrame(candidate, OpHandshake, handshakePayload);

                        int respOp;
                        string respJson = ReadFrame(candidate, out respOp);
                        if (respOp == OpClose)
                        {
                            string closeMsg = ExtractError(respJson);
                            candidate.Dispose();
                            errorMessage = string.IsNullOrEmpty(closeMsg)
                                ? "Discord bağlantıyı reddetti (Client ID geçersiz olabilir)."
                                : closeMsg;
                            return false;
                        }

                        _pipe = candidate;
                        _connectedClientId = cleanId;
                        PipeIndex = i;
                        IsConnected = true;
                        ConnectedUsername = ExtractUsername(respJson);

                        string userDisplay = string.IsNullOrEmpty(ConnectedUsername)
                            ? "Discord Kullanıcısı"
                            : "@" + ConnectedUsername;
                        Logger.Success(string.Format("Pipe #{0} bağlandı ({1}).", i, userDisplay));
                        return true;
                    }
                    catch
                    {
                        if (candidate != null)
                        {
                            try { candidate.Dispose(); } catch { }
                        }
                    }
                }

                errorMessage = "Açık Discord masaüstü istemcisi bulunamadı. Discord'un açık olduğundan emin olun.";
                return false;
            }
        }

        public bool UpdatePresence(RpcConfig config, out string errorMessage)
        {
            errorMessage = "";
            if (config == null)
            {
                errorMessage = "Yapılandırma geçersiz.";
                return false;
            }

            config.Normalize();
            if (string.IsNullOrWhiteSpace(config.ClientId))
            {
                errorMessage = "Client ID girilmedi.";
                return false;
            }

            lock (_ioLock)
            {
                if (!IsConnected || _pipe == null || !_pipe.IsConnected || _connectedClientId != config.ClientId)
                {
                    if (!Connect(config.ClientId, out errorMessage))
                    {
                        return false;
                    }
                }

                try
                {
                    int pid = Process.GetCurrentProcess().Id;
                    string payload = config.BuildSetActivityJson(pid, Guid.NewGuid().ToString("N"));
                    WriteFrame(_pipe, OpFrame, payload);

                    int respOp;
                    string respJson = ReadFrame(_pipe, out respOp);
                    if (respOp == OpPing)
                    {
                        WriteFrame(_pipe, OpPong, respJson);
                        respJson = ReadFrame(_pipe, out respOp);
                    }

                    if (respOp == OpClose || respJson.Contains("\"evt\":\"ERROR\""))
                    {
                        string err = ExtractError(respJson);
                        errorMessage = string.IsNullOrEmpty(err) ? "Discord aktiviteyi kabul etmedi." : err;
                        DisconnectInternal();
                        return false;
                    }

                    Logger.Success("Discord Rich Presence güncellendi.");
                    return true;
                }
                catch (Exception ex)
                {
                    errorMessage = "Bağlantı koptu: " + ex.Message;
                    DisconnectInternal();
                    return false;
                }
            }
        }

        public void ClearPresence()
        {
            lock (_ioLock)
            {
                if (!IsConnected || _pipe == null || !_pipe.IsConnected) return;
                try
                {
                    int pid = Process.GetCurrentProcess().Id;
                    string payload = RpcConfig.BuildClearActivityJson(pid, Guid.NewGuid().ToString("N"));
                    WriteFrame(_pipe, OpFrame, payload);
                    int op;
                    ReadFrame(_pipe, out op);
                    Logger.Info("Discord Rich Presence temizlendi.");
                }
                catch { }
            }
        }

        public void Disconnect()
        {
            lock (_ioLock)
            {
                ClearPresence();
                DisconnectInternal();
                Logger.Info("Discord bağlantısı kapatıldı.");
            }
        }

        private void DisconnectInternal()
        {
            IsConnected = false;
            PipeIndex = -1;
            ConnectedUsername = "";
            _connectedClientId = "";
            if (_pipe != null)
            {
                try { _pipe.Close(); } catch { }
                try { _pipe.Dispose(); } catch { }
                _pipe = null;
            }
        }

        private static void WriteFrame(Stream stream, int opcode, string json)
        {
            byte[] payload = Encoding.UTF8.GetBytes(json);
            byte[] frame = new byte[8 + payload.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(opcode), 0, frame, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(payload.Length), 0, frame, 4, 4);
            Buffer.BlockCopy(payload, 0, frame, 8, payload.Length);
            stream.Write(frame, 0, frame.Length);
            stream.Flush();
        }

        private static string ReadFrame(Stream stream, out int opcode)
        {
            byte[] header = ReadExact(stream, 8);
            opcode = BitConverter.ToInt32(header, 0);
            int length = BitConverter.ToInt32(header, 4);
            if (length <= 0 || length > 1024 * 1024)
            {
                return "";
            }
            byte[] body = ReadExact(stream, length);
            return Encoding.UTF8.GetString(body);
        }

        private static byte[] ReadExact(Stream stream, int count)
        {
            byte[] buf = new byte[count];
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buf, total, count - total);
                if (read <= 0)
                {
                    throw new EndOfStreamException("Discord IPC akışı kapandı.");
                }
                total += read;
            }
            return buf;
        }

        private static string ExtractUsername(string json)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null || !root.ContainsKey("data")) return "";
                Dictionary<string, object> data = root["data"] as Dictionary<string, object>;
                if (data == null || !data.ContainsKey("user")) return "";
                Dictionary<string, object> user = data["user"] as Dictionary<string, object>;
                if (user == null || !user.ContainsKey("username")) return "";
                return Convert.ToString(user["username"]);
            }
            catch
            {
                return "";
            }
        }

        private static string ExtractError(string json)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) return "";
                if (root.ContainsKey("data"))
                {
                    Dictionary<string, object> data = root["data"] as Dictionary<string, object>;
                    if (data != null && data.ContainsKey("message"))
                    {
                        return Convert.ToString(data["message"]);
                    }
                }
                if (root.ContainsKey("message"))
                {
                    return Convert.ToString(root["message"]);
                }
                return "";
            }
            catch
            {
                return "";
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
