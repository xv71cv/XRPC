using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace XRPC.Models
{
    public class RpcConfig
    {
        public string ClientId { get; set; }
        public string ActivityType { get; set; }
        public string Details { get; set; }
        public string DetailsUrl { get; set; }
        public string State { get; set; }
        public string StateUrl { get; set; }
        public string LargeImage { get; set; }
        public string LargeText { get; set; }
        public string LargeUrl { get; set; }
        public string SmallImage { get; set; }
        public string SmallText { get; set; }
        public string SmallUrl { get; set; }
        public bool ShowTimer { get; set; }
        public double TimerOffsetHours { get; set; }
        public string Button1Label { get; set; }
        public string Button1Url { get; set; }
        public string Button2Label { get; set; }
        public string Button2Url { get; set; }
        public bool MinimizeToTray { get; set; }
        public string Language { get; set; }

        public RpcConfig()
        {
            ClientId = "";
            ActivityType = "PLAYING";
            Details = "XRPC ile Özel Durum";
            DetailsUrl = "";
            State = "Kendi resmini ve yazılarını ayarla";
            StateUrl = "";
            LargeImage = "";
            LargeText = "XRPC";
            LargeUrl = "";
            SmallImage = "";
            SmallText = "";
            SmallUrl = "";
            ShowTimer = true;
            TimerOffsetHours = 0;
            Button1Label = "";
            Button1Url = "";
            Button2Label = "";
            Button2Url = "";
            MinimizeToTray = true;
            Language = "TR";
        }

        public static string DefaultPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
        }

        public void Normalize()
        {
            if (ClientId == null) ClientId = "";
            ClientId = ClientId.Trim();

            if (string.IsNullOrEmpty(ActivityType)) ActivityType = "PLAYING";
            string upperType = ActivityType.Trim().ToUpperInvariant();
            if (upperType != "PLAYING" && upperType != "LISTENING" && upperType != "WATCHING" && upperType != "COMPETING")
            {
                upperType = "PLAYING";
            }
            ActivityType = upperType;

            if (Details == null) Details = "";
            if (DetailsUrl == null) DetailsUrl = "";
            if (State == null) State = "";
            if (StateUrl == null) StateUrl = "";
            if (LargeImage == null) LargeImage = "";
            if (LargeText == null) LargeText = "";
            if (LargeUrl == null) LargeUrl = "";
            if (SmallImage == null) SmallImage = "";
            if (SmallText == null) SmallText = "";
            if (SmallUrl == null) SmallUrl = "";
            if (Button1Label == null) Button1Label = "";
            if (Button1Url == null) Button1Url = "";
            if (Button2Label == null) Button2Label = "";
            if (Button2Url == null) Button2Url = "";

            if (double.IsNaN(TimerOffsetHours) || double.IsInfinity(TimerOffsetHours) || TimerOffsetHours < 0)
            {
                TimerOffsetHours = 0;
            }
            else if (TimerOffsetHours > 99999)
            {
                TimerOffsetHours = 99999;
            }

            if (Language != "EN") Language = "TR";
        }

        public static RpcConfig Load(string path = null)
        {
            string target = string.IsNullOrEmpty(path) ? DefaultPath() : path;
            try
            {
                if (!File.Exists(target))
                {
                    RpcConfig def = new RpcConfig();
                    def.Normalize();
                    return def;
                }
                string json = File.ReadAllText(target);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new RpcConfig();
                }
                JavaScriptSerializer ser = new JavaScriptSerializer();
                RpcConfig loaded = ser.Deserialize<RpcConfig>(json);
                if (loaded == null) loaded = new RpcConfig();
                loaded.Normalize();
                return loaded;
            }
            catch
            {
                return new RpcConfig();
            }
        }

        public void Save(string path = null)
        {
            Normalize();
            string target = string.IsNullOrEmpty(path) ? DefaultPath() : path;
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(this);
            File.WriteAllText(target, FormatJson(json));
        }

        public int MapActivityTypeInt()
        {
            Normalize();
            if (ActivityType == "LISTENING") return 2;
            if (ActivityType == "WATCHING") return 3;
            if (ActivityType == "COMPETING") return 5;
            return 0; // PLAYING
        }

        public static bool IsValidHttpUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string trimmed = url.Trim();
            return trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        }

        public string BuildSetActivityJson(int pid, string nonce)
        {
            return BuildSetActivityJson(pid, nonce, DateTime.UtcNow);
        }

        public string BuildSetActivityJson(int pid, string nonce, DateTime utcNow)
        {
            Normalize();

            Dictionary<string, object> activity = new Dictionary<string, object>();
            activity["type"] = MapActivityTypeInt();

            if (!string.IsNullOrWhiteSpace(Details))
            {
                activity["details"] = Details.Trim();
                if (IsValidHttpUrl(DetailsUrl))
                {
                    activity["details_url"] = DetailsUrl.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(State))
            {
                activity["state"] = State.Trim();
                if (IsValidHttpUrl(StateUrl))
                {
                    activity["state_url"] = StateUrl.Trim();
                }
            }

            if (ShowTimer)
            {
                DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                long nowSeconds = (long)(utcNow - epoch).TotalSeconds;
                long offsetSeconds = (long)Math.Round(TimerOffsetHours * 3600.0);
                long startTimestamp = nowSeconds - offsetSeconds;
                if (startTimestamp < 0) startTimestamp = 0;

                Dictionary<string, object> timestamps = new Dictionary<string, object>();
                timestamps["start"] = startTimestamp;
                activity["timestamps"] = timestamps;
            }

            Dictionary<string, object> assets = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(LargeImage))
            {
                assets["large_image"] = LargeImage.Trim();
                if (!string.IsNullOrWhiteSpace(LargeText))
                {
                    assets["large_text"] = LargeText.Trim();
                }
                if (IsValidHttpUrl(LargeUrl))
                {
                    assets["large_url"] = LargeUrl.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(SmallImage))
            {
                assets["small_image"] = SmallImage.Trim();
                if (!string.IsNullOrWhiteSpace(SmallText))
                {
                    assets["small_text"] = SmallText.Trim();
                }
                if (IsValidHttpUrl(SmallUrl))
                {
                    assets["small_url"] = SmallUrl.Trim();
                }
            }

            if (assets.Count > 0)
            {
                activity["assets"] = assets;
            }

            List<Dictionary<string, object>> buttons = new List<Dictionary<string, object>>();
            if (!string.IsNullOrWhiteSpace(Button1Label) && IsValidHttpUrl(Button1Url))
            {
                Dictionary<string, object> b1 = new Dictionary<string, object>();
                b1["label"] = Button1Label.Trim();
                b1["url"] = Button1Url.Trim();
                buttons.Add(b1);
            }
            if (!string.IsNullOrWhiteSpace(Button2Label) && IsValidHttpUrl(Button2Url))
            {
                Dictionary<string, object> b2 = new Dictionary<string, object>();
                b2["label"] = Button2Label.Trim();
                b2["url"] = Button2Url.Trim();
                buttons.Add(b2);
            }
            if (buttons.Count > 0)
            {
                activity["buttons"] = buttons;
            }

            Dictionary<string, object> args = new Dictionary<string, object>();
            args["pid"] = pid;
            args["activity"] = activity;

            Dictionary<string, object> frame = new Dictionary<string, object>();
            frame["cmd"] = "SET_ACTIVITY";
            frame["args"] = args;
            frame["nonce"] = string.IsNullOrEmpty(nonce) ? Guid.NewGuid().ToString("N") : nonce;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Serialize(frame);
        }

        public static string BuildClearActivityJson(int pid, string nonce)
        {
            Dictionary<string, object> args = new Dictionary<string, object>();
            args["pid"] = pid;
            args["activity"] = null;

            Dictionary<string, object> frame = new Dictionary<string, object>();
            frame["cmd"] = "SET_ACTIVITY";
            frame["args"] = args;
            frame["nonce"] = string.IsNullOrEmpty(nonce) ? Guid.NewGuid().ToString("N") : nonce;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            return ser.Serialize(frame);
        }

        private static string FormatJson(string raw)
        {
            // Lightweight deterministic pretty-printer for config.json readability
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            bool inQuotes = false;
            int indent = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '"' && (i == 0 || raw[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                    continue;
                }
                if (inQuotes)
                {
                    sb.Append(ch);
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    indent++;
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == '}' || ch == ']')
                {
                    sb.AppendLine();
                    indent = Math.Max(0, indent - 1);
                    sb.Append(new string(' ', indent * 2));
                    sb.Append(ch);
                }
                else if (ch == ',')
                {
                    sb.Append(ch);
                    sb.AppendLine();
                    sb.Append(new string(' ', indent * 2));
                }
                else if (ch == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
