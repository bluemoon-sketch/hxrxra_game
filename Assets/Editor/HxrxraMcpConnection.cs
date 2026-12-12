using System;
using System.IO;
using System.Diagnostics;
using System.Net.Sockets;
using System.Threading.Tasks;
using MCPForUnity.Editor.Services;
using UnityEditor;

// Connect this editor to the locally installed MCP service after compilation.
[InitializeOnLoad]
public static class HxrxraMcpConnection
{
    static HxrxraMcpConnection() => EditorApplication.delayCall += ConnectWhenReady;

    [MenuItem("Horora/Connect MCP")]
    public static void ConnectWhenReady()
    {
        if (UnityEngine.Application.isBatchMode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += ConnectWhenReady;
            return;
        }
        _ = ConnectAsync();
    }

    private static async Task ConnectAsync()
    {
        try
        {
            var config = EditorConfigurationCache.Instance;
            config.SetUseHttpTransport(true);
            config.SetHttpTransportScope("local");
            config.SetHttpBaseUrl("http://127.0.0.1:8080");
            string localRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "hxrxra-mcp");
            string executable = Path.Combine(localRoot, "venv", "Scripts", "mcp-for-unity.exe");
            if (!await IsListening())
            {
                if (!File.Exists(executable)) return;
                var start = new ProcessStartInfo(executable, "--transport http --http-url http://127.0.0.1:8080 --default-instance hxrxra_game")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = localRoot
                };
                start.EnvironmentVariables["UNITY_MCP_TELEMETRY_ENABLED"] = "false";
                Process.Start(start)?.Dispose();
                for (int i = 0; i < 30 && !await IsListening(); i++) await Task.Delay(1000);
            }
            if (!MCPServiceLocator.Bridge.IsRunning)
                await MCPServiceLocator.Bridge.StartAsync();
            Directory.CreateDirectory("Logs/MCP");
            File.WriteAllText("Logs/MCP/unity-connection.txt", "Connected=" + MCPServiceLocator.Bridge.IsRunning + "\n" + DateTime.UtcNow.ToString("O"));
        }
        catch (Exception exception)
        {
            UnityEngine.Debug.LogWarning("MCP connection: " + exception.Message);
        }
    }

    private static async Task<bool> IsListening()
    {
        using (var client = new TcpClient())
        {
            try
            {
                var connect = client.ConnectAsync("127.0.0.1", 8080);
                if (await Task.WhenAny(connect, Task.Delay(500)) != connect) return false;
                await connect;
                return true;
            }
            catch { return false; }
        }
    }
}
