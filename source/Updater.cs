using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Mini
{
    static class Updater
    {
        const string Latest = "https://api.github.com/repos/sethhs/spotify-mini/releases/latest";
        public static readonly Version Current = Trim(typeof(Mini).Assembly.GetName().Version);
        // Path captured before the swap: SelfPath() follows the open handle to the renamed .old file.
        public static string Installed;

        static Version Trim(Version v) { return new Version(v.Major, v.Minor, Math.Max(v.Build, 0)); }

        public static string PickExe(string json, Version current, out string tag)
        {
            var root = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            tag = root["tag_name"] as string ?? "";
            Version v;
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out v) || Trim(v) <= current) return null;
            foreach (Dictionary<string, object> a in (System.Collections.ArrayList)root["assets"])
                if (((string)a["name"]).EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return (string)a["browser_download_url"];
            return null;
        }

        // Downloads the newest release over the running exe; it takes effect on the next launch. Returns the new tag or null.
        public static async Task<string> Run()
        {
            var exe = SelfPath();
            string fresh = exe + ".new", old = exe + ".old";
            Delete(old); Delete(fresh);
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "SpotifyMini/" + Current;
                    string tag, url = PickExe(await wc.DownloadStringTaskAsync(Latest), Current, out tag);
                    if (url == null) return null;
                    await wc.DownloadFileTaskAsync(url, fresh);
                    if (new FileInfo(fresh).Length < 100000) { Delete(fresh); return null; }
                    File.Move(exe, old);
                    try { File.Move(fresh, exe); }
                    catch { File.Move(old, exe); throw; }
                    Installed = exe;
                    return tag;
                }
            }
            catch (Exception) { Delete(fresh); return null; }
        }

        static void Delete(string path)
        {
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public static void SelfTest()
        {
            Func<string, string> json = t => "{\"tag_name\":\"" + t + "\",\"assets\":[{\"name\":\"notes.txt\",\"browser_download_url\":\"x\"},{\"name\":\"spotify-mini-" + t + "-win-x64.exe\",\"browser_download_url\":\"u\"}]}";
            var cur = new Version(1, 3, 0);
            string tag;
            if (PickExe(json("v1.3.0"), cur, out tag) != null) throw new Exception("same version offered");
            if (PickExe(json("v1.2.9"), cur, out tag) != null) throw new Exception("older version offered");
            if (PickExe(json("v1.4.0"), cur, out tag) != "u" || tag != "v1.4.0") throw new Exception("newer version missed");
            if (PickExe("{\"tag_name\":\"v2.0.0\",\"assets\":[]}", cur, out tag) != null) throw new Exception("release without exe offered");
            MessageBox.Show("Updater self-test passed");
        }
    }
}
