using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using JamaatHush.Core;

namespace JamaatHush.Widget
{
    public class DeviceInfo
    {
        public string Id = "";
        public string Name = "";
        public int AppliedVer = 0;
        public double LastSeenMs = 0;
    }

    public class PullResult
    {
        public bool Ok = false;
        public int Status = 0;
        public int Ver = 0;
        public bool Unchanged = false;
        public string DocJson = "";
        public string Error = "";
    }

    public class PushResult
    {
        public bool Ok = false;
        public int Status = 0;
        public int Ver = 0;
        public string Error = "";
    }

    public class HeartbeatResult
    {
        public bool Ok = false;
        public int Status = 0;
        public int Ver = 0;
        public double NowMs = 0;
        public int Updated = 0;
        public List<DeviceInfo> Devices = new List<DeviceInfo>();
        public string Error = "";
    }

    // Small JSON-over-HTTPS client for the JamaatHush Cloudflare Worker.
    public static class SyncClient
    {
        public static string NormalizeServer(string server)
        {
            string s = (server ?? "").Trim();
            if (s.Length == 0) return "";
            if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                s = "https://" + s;
            return s.TrimEnd('/');
        }

        static string DescribeFailure(WebException we)
        {
            HttpWebResponse resp = we.Response as HttpWebResponse;
            if (resp != null)
            {
                int code = (int)resp.StatusCode;
                resp.Close();
                if (code == 401) return "Wrong passphrase - check capitals and spaces";
                if (code == 404) return "That address is not a JamaatHush server";
                if (code == 413) return "Settings are too large for the server";
                if (code == 400) return "The server rejected the request";
                return "Server error (" + code + ")";
            }
            if (we.Status == WebExceptionStatus.TrustFailure) return "The server certificate is not trusted";
            if (we.Status == WebExceptionStatus.NameResolutionFailure) return "Can't find that server address";
            if (we.Status == WebExceptionStatus.ConnectFailure) return "Can't reach the server";
            if (we.Status == WebExceptionStatus.Timeout) return "The server took too long to answer";
            return "Can't reach the server (" + we.Status + ")";
        }

        static string Request(string method, string url, string pass, string jsonBody, int timeoutMs, out int status)
        {
            status = 0;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.KeepAlive = false;
            req.AllowAutoRedirect = false;
            req.UserAgent = "JamaatHush";
            req.Accept = "application/json";
            if (!string.IsNullOrEmpty(pass))
                req.Headers["Authorization"] = "Bearer " + pass;
            if (jsonBody != null)
            {
                byte[] data = Encoding.UTF8.GetBytes(jsonBody);
                req.ContentType = "application/json; charset=utf-8";
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                status = (int)resp.StatusCode;
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
        }

        static string ErrorText(Exception ex)
        {
            WebException we = ex as WebException;
            if (we != null) return DescribeFailure(we);
            return ex.Message;
        }

        // GET /api/settings?since=ver
        public static PullResult Pull(string server, string pass, int sinceVer)
        {
            PullResult r = new PullResult();
            string url = NormalizeServer(server) + "/api/settings?since=" + sinceVer.ToString(CultureInfo.InvariantCulture);
            try
            {
                int status;
                string body = Request("GET", url, pass, null, 15000, out status);
                Dictionary<string, object> d = Json.ParseObject(body);
                if (d == null) { r.Error = "Unexpected answer from the server"; return r; }
                r.Status = status;
                r.Ver = Json.Int(d, "ver", 0);
                r.Unchanged = Json.Bool(d, "unchanged", false);
                object docObj;
                if (d.TryGetValue("doc", out docObj) && docObj != null)
                {
                    Dictionary<string, object> dd = docObj as Dictionary<string, object>;
                    if (dd != null && dd.Count > 0) r.DocJson = Json.Write(dd);
                }
                r.Ok = true;
                return r;
            }
            catch (Exception ex)
            {
                WebException we = ex as WebException;
                if (we != null && we.Response is HttpWebResponse) r.Status = (int)((HttpWebResponse)we.Response).StatusCode;
                r.Error = ErrorText(ex);
                return r;
            }
        }

        // PUT /api/settings  {doc: {...}, baseVer: n}
        public static PushResult Push(string server, string pass, string docJson, int baseVer)
        {
            PushResult r = new PushResult();
            string url = NormalizeServer(server) + "/api/settings";
            string body = "{\"doc\":" + (string.IsNullOrEmpty(docJson) ? "{}" : docJson) +
                          ",\"baseVer\":" + baseVer.ToString(CultureInfo.InvariantCulture) + "}";
            try
            {
                int status;
                string text = Request("PUT", url, pass, body, 15000, out status);
                Dictionary<string, object> d = Json.ParseObject(text);
                if (d == null) { r.Error = "Unexpected answer from the server"; return r; }
                r.Status = status;
                r.Ver = Json.Int(d, "ver", 0);
                r.Ok = true;
                return r;
            }
            catch (Exception ex)
            {
                WebException we = ex as WebException;
                if (we != null && we.Response is HttpWebResponse) r.Status = (int)((HttpWebResponse)we.Response).StatusCode;
                r.Error = ErrorText(ex);
                return r;
            }
        }

        // POST /api/heartbeat  {id, name, appliedVer}
        public static HeartbeatResult Heartbeat(string server, string pass, string deviceId, string deviceName, int appliedVer)
        {
            HeartbeatResult r = new HeartbeatResult();
            string url = NormalizeServer(server) + "/api/heartbeat";
            string body = "{\"id\":" + Json.Esc(deviceId) + ",\"name\":" + Json.Esc(deviceName) +
                          ",\"appliedVer\":" + appliedVer.ToString(CultureInfo.InvariantCulture) + "}";
            try
            {
                int status;
                string text = Request("POST", url, pass, body, 15000, out status);
                Dictionary<string, object> d = Json.ParseObject(text);
                if (d == null) { r.Error = "Unexpected answer from the server"; return r; }
                r.Status = status;
                r.Ok = true;
                r.Ver = Json.Int(d, "ver", 0);
                r.NowMs = Json.Num(d, "now", 0);
                r.Updated = (int)Math.Min(int.MaxValue, Json.Num(d, "updated", 0));
                object listObj;
                if (d.TryGetValue("devices", out listObj))
                {
                    List<object> list = listObj as List<object>;
                    if (list != null)
                    {
                        foreach (object o in list)
                        {
                            Dictionary<string, object> dd = o as Dictionary<string, object>;
                            if (dd == null) continue;
                            DeviceInfo di = new DeviceInfo();
                            di.Id = Json.Str(dd, "id", "");
                            di.Name = Json.Str(dd, "name", "");
                            di.AppliedVer = Json.Int(dd, "appliedVer", 0);
                            di.LastSeenMs = Json.Num(dd, "lastSeen", 0);
                            r.Devices.Add(di);
                        }
                    }
                }
                return r;
            }
            catch (Exception ex)
            {
                WebException we = ex as WebException;
                if (we != null && we.Response is HttpWebResponse) r.Status = (int)((HttpWebResponse)we.Response).StatusCode;
                r.Error = ErrorText(ex);
                return r;
            }
        }

        // Quick check used by the setup dialog. Returns "" when fine, else a readable error.
        public static string TestConnection(string server, string pass)
        {
            if (NormalizeServer(server).Length == 0) return "Enter the server address";
            if (string.IsNullOrEmpty(pass)) return "Enter the passphrase";
            PullResult p = Pull(server, pass, 0);
            if (!p.Ok) return p.Error;
            return "";
        }
    }
}
