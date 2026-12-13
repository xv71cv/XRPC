using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using XRPC.Models;
using XRPC.Services;

namespace XRPC.Tests
{
    public static class XrpcTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        private static void Assert(bool condition, string name)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  [PASS] " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + name);
            }
        }

        public static int Main()
        {
            Console.WriteLine("Running XRPC deterministic unit tests...");

            TestConfigRoundtripAndClamp();
            TestBuildSetActivityJson();
            TestActivityTypes();
            TestImageUrlValidation();

            Console.WriteLine(string.Format("Results: {0} passed, {1} failed.", _passed, _failed));
            return _failed > 0 ? 1 : 0;
        }

        private static void TestConfigRoundtripAndClamp()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "xrpc_test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                RpcConfig cfg = new RpcConfig();
                cfg.ClientId = "123456789012345678";
                cfg.ActivityType = "WATCHING";
                cfg.Details = "Test Başlık";
                cfg.State = "Alt Satır";
                cfg.LargeImage = "https://files.catbox.moe/sample.png";
                cfg.LargeText = "Büyük Resim";
                cfg.SmallImage = "https://files.catbox.moe/badge.gif";
                cfg.ShowTimer = true;
                cfg.TimerOffsetHours = 12.5;
                cfg.Button1Label = "GitHub";
                cfg.Button1Url = "https://github.com/xv71cv/XRPC";
                cfg.Save(tmp);

                RpcConfig loaded = RpcConfig.Load(tmp);
                Assert(loaded.ClientId == "123456789012345678", "RpcConfig roundtrip preserves ClientId");
                Assert(loaded.ActivityType == "WATCHING", "RpcConfig roundtrip preserves ActivityType");
                Assert(loaded.Details == "Test Başlık", "RpcConfig roundtrip preserves Details");
                Assert(loaded.LargeImage == "https://files.catbox.moe/sample.png", "RpcConfig roundtrip preserves LargeImage URL");
                Assert(loaded.SmallImage == "https://files.catbox.moe/badge.gif", "RpcConfig roundtrip preserves SmallImage URL");
                Assert(Math.Abs(loaded.TimerOffsetHours - 12.5) < 0.001, "RpcConfig roundtrip preserves TimerOffsetHours");
                Assert(loaded.Button1Label == "GitHub", "RpcConfig roundtrip preserves Button1Label");

                cfg.TimerOffsetHours = -5;
                cfg.Normalize();
                Assert(Math.Abs(cfg.TimerOffsetHours) < 0.001, "RpcConfig clamps negative TimerOffsetHours to 0");

                cfg.TimerOffsetHours = 150000;
                cfg.Normalize();
                Assert(Math.Abs(cfg.TimerOffsetHours - 99999) < 0.001, "RpcConfig clamps huge TimerOffsetHours to 99999");
            }
            finally
            {
                if (File.Exists(tmp)) File.Delete(tmp);
            }
        }

        private static void TestBuildSetActivityJson()
        {
            RpcConfig cfg = new RpcConfig();
            cfg.ClientId = "123456789012345678";
            cfg.ActivityType = "PLAYING";
            cfg.Details = "Özel Durum";
            cfg.State = "İstediğin resim";
            cfg.LargeImage = "https://files.catbox.moe/custom.png";
            cfg.LargeText = "Hover Metni";
            cfg.SmallImage = "";
            cfg.ShowTimer = true;
            cfg.TimerOffsetHours = 2.0;
            cfg.Button1Label = "İndir";
            cfg.Button1Url = "https://github.com/xv71cv/XRPC";
            cfg.Button2Label = "Geçersiz Buton";
            cfg.Button2Url = "javascript:alert(1)";

            DateTime fixedNow = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
            string json = cfg.BuildSetActivityJson(4242, "nonce-123", fixedNow);

            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            Assert(Convert.ToString(root["cmd"]) == "SET_ACTIVITY", "IPC frame cmd is SET_ACTIVITY");

            Dictionary<string, object> args = root["args"] as Dictionary<string, object>;
            Assert(Convert.ToInt32(args["pid"]) == 4242, "IPC args pid matches");

            Dictionary<string, object> act = args["activity"] as Dictionary<string, object>;
            Assert(Convert.ToInt32(act["type"]) == 0, "Activity type PLAYING maps to 0");
            Assert(Convert.ToString(act["details"]) == "Özel Durum", "Activity details preserved");

            Dictionary<string, object> assets = act["assets"] as Dictionary<string, object>;
            Assert(Convert.ToString(assets["large_image"]) == "https://files.catbox.moe/custom.png", "Activity includes custom large_image URL");
            Assert(!assets.ContainsKey("small_image"), "Activity omits empty small_image");

            Dictionary<string, object> ts = act["timestamps"] as Dictionary<string, object>;
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            long expectedStart = (long)(fixedNow - epoch).TotalSeconds - 7200;
            Assert(Convert.ToInt64(ts["start"]) == expectedStart, "Activity timestamps.start accounts for TimerOffsetHours");

            object[] btns = act["buttons"] as object[];
            Assert(btns != null && btns.Length == 1, "Activity filters out non-http(s) button URL");
        }

        private static void TestActivityTypes()
        {
            RpcConfig cfg = new RpcConfig();
            cfg.ActivityType = "LISTENING";
            Assert(cfg.MapActivityTypeInt() == 2, "LISTENING maps to 2");
            cfg.ActivityType = "WATCHING";
            Assert(cfg.MapActivityTypeInt() == 3, "WATCHING maps to 3");
            cfg.ActivityType = "COMPETING";
            Assert(cfg.MapActivityTypeInt() == 5, "COMPETING maps to 5");
            cfg.ActivityType = "UNKNOWN";
            Assert(cfg.MapActivityTypeInt() == 0, "Invalid activity type falls back to PLAYING (0)");
        }

        private static void TestImageUrlValidation()
        {
            Assert(ImageUploader.IsValidImageUrl("https://files.catbox.moe/abc.png"), "Accepts HTTPS image URL");
            Assert(ImageUploader.IsValidImageUrl("http://example.com/a.gif"), "Accepts HTTP image URL");
            Assert(ImageUploader.IsValidImageUrl("my_discord_asset_1"), "Accepts Discord Asset Key");
            Assert(!ImageUploader.IsValidImageUrl("javascript:alert(1)"), "Rejects javascript: URI");
            Assert(!ImageUploader.IsValidImageUrl("file:///C:/test.png"), "Rejects file: URI");
            Assert(!ImageUploader.IsValidImageUrl("data:image/png;base64,AAA"), "Rejects data: URI");
            Assert(!ImageUploader.IsValidImageUrl("https://bad url.com/a.png"), "Rejects URL with whitespace");
        }
    }
}
