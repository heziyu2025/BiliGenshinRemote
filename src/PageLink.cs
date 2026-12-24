using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

class PageLink : IDisposable
{
    readonly JavaScriptSerializer json = new JavaScriptSerializer
    {
        MaxJsonLength = 16777216
    };
    ClientWebSocket socket;
    int seq;
    string expectedPath;
    const string Origin = "https://bilipc.bilibili.com";
    internal static bool MatchesPage(string url, string page)
    {
        if (page != "player" && page != "index")
            return false;
        return url != null && url.Split('?', '#')[0] == Origin + "/" + page + ".html";
    }

    // Validate the local listener before discovery, then the document on every evaluation.
    public static int ClientPort()
    {
        if (!File.Exists(PortFile) || new FileInfo(PortFile).Length > 4096)
            throw new IOException("未连接");
        int port;
        if (!int.TryParse(File.ReadLines(PortFile).FirstOrDefault(), out port) || port < 1024 || port > 65535 || !ClientOwnsPort(port))
            throw new IOException("未找到本机客户端端口");
        return port;
    }

    public static bool Available()
    {
        try
        {
            return ClientPort() > 0;
        }
        catch
        {
            return false;
        }
    }

    static string ReadPages(WebResponse response)
    {
        const int limit = 1024 * 1024;
        if (response.ContentLength > limit)
            throw new InvalidDataException();
        using (var reader = new StreamReader(response.GetResponseStream()))
        {
            var buffer = new char[limit + 1];
            int read = reader.ReadBlock(buffer, 0, buffer.Length);
            if (read > limit)
                throw new InvalidDataException();
            return new string (buffer, 0, read);
        }
    }

    public static string PortFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "bilibili", "DevToolsActivePort");

    class Page
    {
        public string url { get; set; }
        public string id { get; set; }
        public string type { get; set; }
    }

    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr rows, ref int size, bool sort, int family, int kind, int reserved);
    static bool ClientOwnsPort(int port)
    {
        int size = 0;
        GetExtendedTcpTable(IntPtr.Zero, ref size, false, 2, 3, 0);
        if (size < 4)
            return false;
        var buf = Marshal.AllocHGlobal(size);
        try
        {
            if (GetExtendedTcpTable(buf, ref size, false, 2, 3, 0) != 0)
                return false;
            int n = Marshal.ReadInt32(buf);
            for (int i = 0; i < n; i++)
            {
                var row = IntPtr.Add(buf, 4 + 24 * i);
                if (Marshal.ReadInt32(row, 4) != 0x0100007f || Marshal.ReadByte(row, 8) * 256 + Marshal.ReadByte(row, 9) != port)
                    continue;
                using (var p = Process.GetProcessById(Marshal.ReadInt32(row, 20)))
                {
                    return p.ProcessName == "哔哩哔哩" && p.SessionId == Process.GetCurrentProcess().SessionId;
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }

        return false;
    }

    public async Task Connect(string page)
    {
        if (page != "player" && page != "index")
            throw new ArgumentException("Unexpected client page");
        expectedPath = "/" + page + ".html";
        var port = ClientPort();
        string root = "127.0.0.1:" + port;
        var req = (HttpWebRequest)WebRequest.Create("http://" + root + "/json/list");
        req.Proxy = null;
        req.AllowAutoRedirect = false;
        req.Timeout = 2000;
        req.ReadWriteTimeout = 2000;
        using (var res = req.GetResponse())
        {
            var target = json.Deserialize<Page[]>(ReadPages(res)).First(x => x?.type == "page" && MatchesPage(x.url, page));
            if (!Regex.IsMatch(target.id, @"^[a-zA-Z0-9-]{1,64}$"))
                throw new IOException();
            if (!ClientOwnsPort(port))
                throw new IOException();
            socket = new ClientWebSocket();
            socket.Options.Proxy = null;
            using (var ct = new CancellationTokenSource(3000))
                await socket.ConnectAsync(new Uri("ws://" + root + "/devtools/page/" + target.id), ct.Token).ConfigureAwait(false);
        }
    }

    public async Task<string> Eval(string expr, bool gesture = false)
    {
        if (expectedPath == null)
            throw new InvalidOperationException();
        string guard = "location.origin===" + json.Serialize(Origin) + "&&location.pathname===" + json.Serialize(expectedPath);
        // Do not deliver the library to a target that has navigated away.
        string guarded = "(()=>{if(!(" + guard + "))throw Error('page changed');return (" + expr.Trim().TrimEnd(';') + ");})()";
        int id = ++seq;
        string qq = json.Serialize(new { id, method = "Runtime.evaluate", @params = new { expression = "JSON.stringify(" + guarded + ")", returnByValue = true, userGesture = gesture } });
        using (var ct = new CancellationTokenSource(3000))
        {
            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(qq)), WebSocketMessageType.Text, true, ct.Token).ConfigureAwait(false);
            var buffer = new byte[16384];
            while (true)
                using (var msg = new MemoryStream())
                {
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct.Token).ConfigureAwait(false);
                        if (part.MessageType == WebSocketMessageType.Close || msg.Length > 16000000)
                            throw new IOException();
                        msg.Write(buffer, 0, part.Count);
                    }
                    while (!part.EndOfMessage);
                    var r = json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(msg.ToArray()));
                    if (!r.ContainsKey("id") || Convert.ToInt32(r["id"]) != id)
                        continue;
                    if (!r.ContainsKey("result"))
                        throw new IOException();
                    var rr = (Dictionary<string, object>)r["result"];
                    if (rr.ContainsKey("exceptionDetails"))
                        throw new InvalidOperationException("播放页接口不可用");
                    var value = (Dictionary<string, object>)rr["result"];
                    return value.ContainsKey("value") ? (string)value["value"] : "null";
                }
        }
    }

    public void Dispose()
    {
        if (socket != null)
        {
            socket.Dispose();
            socket = null;
        }
    }
}
