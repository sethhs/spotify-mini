using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

static class SpotifyApi
{
    public const int Port = 43821;
    public static readonly string Redirect = "http://127.0.0.1:" + Port + "/callback";
    const string RegKey = @"Software\Spotify Mini";
    static readonly System.Web.Script.Serialization.JavaScriptSerializer Json = new System.Web.Script.Serialization.JavaScriptSerializer();
    static string access;
    static DateTime accessUntil;
    static TcpListener activeLogin;

    public class Failure : Exception { public Failure(string m) : base(m) { } }
    public class Cancelled : Failure { public Cancelled() : base("Login restarted") { } }

    public static string Explain(Exception e) { return e is Failure ? e.Message : "Something went wrong talking to Spotify"; }

    public static bool Connected { get { return Refresh != null && ClientId != null; } }
    public static string ClientId { get { return Read("SpotifyClientId"); } }

    static string Refresh
    {
        get
        {
            var s = Read("SpotifyRefresh");
            if (s == null) return null;
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) { if (e is CryptographicException || e is FormatException) return null; throw; }
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RegKey))
                if (value == null) k.DeleteValue("SpotifyRefresh", false);
                else k.SetValue("SpotifyRefresh", Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)));
        }
    }

    static string Read(string name)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RegKey)) return k.GetValue(name) as string;
    }

    public static void Disconnect() { Refresh = null; access = null; }

    public static async Task Login(string clientId)
    {
        string verifier = Url64(RandomBytes(48)), state = Url64(RandomBytes(16));
        string challenge;
        using (var sha = SHA256.Create()) challenge = Url64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        if (activeLogin != null) activeLogin.Stop();
        var listener = new TcpListener(IPAddress.Loopback, Port);
        activeLogin = listener;
        try { listener.Start(); }
        catch (SocketException) { throw new Failure("Port " + Port + " is in use by another app"); }
        try
        {
            System.Diagnostics.Process.Start("https://accounts.spotify.com/authorize?response_type=code&client_id=" + Uri.EscapeDataString(clientId)
                + "&scope=user-read-playback-state%20user-modify-playback-state&redirect_uri=" + Uri.EscapeDataString(Redirect)
                + "&code_challenge_method=S256&code_challenge=" + challenge + "&state=" + state);
            var deadline = DateTime.UtcNow.AddMinutes(5);
            Dictionary<string, string> q = null;
            while (q == null)
            {
                var accept = listener.AcceptTcpClientAsync();
                if (await Task.WhenAny(accept, Task.Delay(deadline - DateTime.UtcNow < TimeSpan.Zero ? TimeSpan.Zero : deadline - DateTime.UtcNow)) != accept)
                    throw new Failure("Timed out waiting for the Spotify login");
                TcpClient c;
                try { c = accept.Result; }
                catch (AggregateException) { throw new Cancelled(); }
                try { using (c) q = await ReadCallback(c); }
                catch (System.IO.IOException) { q = null; }
                catch (SocketException) { q = null; }
            }
            string v;
            if (q.TryGetValue("error", out v)) throw new Failure(v == "access_denied" ? "Login was cancelled" : "Spotify said: " + v);
            if (!q.TryGetValue("state", out v) || v != state || !q.ContainsKey("code")) throw new Failure("Bad login response");
            var tok = await Token(new NameValueCollection { { "grant_type", "authorization_code" }, { "code", q["code"] },
                { "redirect_uri", Redirect }, { "client_id", clientId }, { "code_verifier", verifier } });
            using (var k = Registry.CurrentUser.CreateSubKey(RegKey)) k.SetValue("SpotifyClientId", clientId);
            Refresh = (string)tok["refresh_token"];
        }
        finally
        {
            listener.Stop();
            if (activeLogin == listener) activeLogin = null;
        }
    }

    static async Task<Dictionary<string, string>> ReadCallback(TcpClient c)
    {
        var s = c.GetStream();
        s.ReadTimeout = 5000;
        var buf = new byte[8192];
        int n = 0;
        var read = s.ReadAsync(buf, 0, buf.Length);
        if (await Task.WhenAny(read, Task.Delay(5000)) != read) return null;
        n = read.Result;
        var line = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];
        var parts = line.Split(' ');
        if (parts.Length < 2 || parts[0] != "GET" || !parts[1].StartsWith("/callback")) return null;
        var html = "<html><body style=\"font-family:Segoe UI,sans-serif;background:#121212;color:#fff;text-align:center;padding-top:80px\">"
                 + "<h2>Spotify Mini is connected</h2><p>You can close this tab.</p></body></html>";
        var body = Encoding.UTF8.GetBytes(html);
        var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
        await s.WriteAsync(head, 0, head.Length);
        await s.WriteAsync(body, 0, body.Length);
        var q = new Dictionary<string, string>();
        int qi = parts[1].IndexOf('?');
        if (qi >= 0)
            foreach (var kv in parts[1].Substring(qi + 1).Split('&'))
            {
                int e = kv.IndexOf('=');
                if (e > 0) q[kv.Substring(0, e)] = Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '));
            }
        return q;
    }

    static async Task<Dictionary<string, object>> Token(NameValueCollection form)
    {
        using (var wc = new WebClient())
        {
            try
            {
                var res = Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(await wc.UploadValuesTaskAsync("https://accounts.spotify.com/api/token", form)));
                access = (string)res["access_token"];
                accessUntil = DateTime.UtcNow.AddSeconds(Convert.ToInt32(res["expires_in"]) - 60);
                return res;
            }
            catch (WebException e)
            {
                var r = e.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.BadRequest && form["grant_type"] == "refresh_token")
                {
                    Disconnect();
                    throw new Failure("Spotify login expired, connect again in settings");
                }
                if (r != null && r.StatusCode == HttpStatusCode.BadRequest)
                    throw new Failure("Spotify rejected the login, check the Client ID and redirect URI");
                throw new Failure("Couldn't reach Spotify");
            }
        }
    }

    static async Task<string> Access()
    {
        if (access != null && DateTime.UtcNow < accessUntil) return access;
        var rt = Refresh;
        if (rt == null || ClientId == null) throw new Failure("Connect Spotify in settings");
        var res = await Token(new NameValueCollection { { "grant_type", "refresh_token" }, { "refresh_token", rt }, { "client_id", ClientId } });
        object nrt;
        if (res.TryGetValue("refresh_token", out nrt) && nrt is string) Refresh = (string)nrt;
        return access;
    }

    static async Task<string> Call(string method, string path)
    {
        for (int attempt = 0; ; attempt++)
        {
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.Authorization] = "Bearer " + await Access();
                try
                {
                    return method == "GET" ? await wc.DownloadStringTaskAsync("https://api.spotify.com/v1" + path)
                                           : await wc.UploadStringTaskAsync("https://api.spotify.com/v1" + path, method, "");
                }
                catch (WebException e)
                {
                    var r = e.Response as HttpWebResponse;
                    int code = r == null ? 0 : (int)r.StatusCode;
                    if (code == 401 && attempt == 0) { access = null; continue; }
                    if (code == 404) throw new Failure("No active Spotify device");
                    if (code == 403) throw new Failure("Volume needs Spotify Premium");
                    if (code == 429) throw new Failure("Slow down, Spotify is rate limiting");
                    throw new Failure("Couldn't reach Spotify");
                }
            }
        }
    }

    public static async Task<int> GetVolume()
    {
        var s = await Call("GET", "/me/player");
        if (string.IsNullOrEmpty(s)) throw new Failure("No active Spotify device");
        var dev = Json.Deserialize<Dictionary<string, object>>(s)["device"] as Dictionary<string, object>;
        object v;
        if (dev == null || !dev.TryGetValue("volume_percent", out v) || v == null) throw new Failure("This device has no volume control");
        return Convert.ToInt32(v);
    }

    public static Task SetVolume(int pct) { return Call("PUT", "/me/player/volume?volume_percent=" + pct); }

    static byte[] RandomBytes(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
    static string Url64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
}
