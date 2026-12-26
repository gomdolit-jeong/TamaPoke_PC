using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Web.WebView2.Core;

namespace TamaPoke.Utils.Web
{
    // 웹판에서 가져온 게임 화면 파일 (프로그램 옆의 Web 폴더. Tools/update-web.ps1이 웹판을 빌드해서 만듭니다)
    public static class WebFiles
    {
        // WebView2가 없을 때 안내할 마이크로소프트 설치 페이지
        public const string RUNTIME_URL = "https://developer.microsoft.com/microsoft-edge/webview2/";

        public static string Folder => Path.Combine(AppPaths.BaseDir, "Web");
        public static bool Exist => File.Exists(Path.Combine(Folder, "index.html"));

        // 웹 화면을 띄우는 WebView2가 이 PC에 있는지 (윈도우 11과 업데이트한 윈도우 10에는 들어 있음)
        public static bool HasRuntime()
        {
            try { return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()); }
            catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or DllNotFoundException or BadImageFormatException) { return false; }
        }

        // 실행 파일에 넣어 둔 pc.js, pc.css, icons.ttf
        public static byte[] ReadEmbedded(string name)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }

        public static string ReadEmbeddedText(string name) => Encoding.UTF8.GetString(ReadEmbedded(name));
    }
}
