using System;
using System.IO;
using Newtonsoft.Json.Linq;
using PD.Data;

namespace PD.Tests
{
    /// <summary>
    /// 테스트가 읽는 파일의 자리. 유니티(작업 폴더가 프로젝트 맨 위)와 dotnet(Tools/dotnet, 실행 파일은 bin 아래)에서 모두 찾는다.
    /// </summary>
    static class TestPaths
    {
        static string _root;

        public static string ProjectRoot
        {
            get
            {
                if (_root == null) _root = FindRoot();
                return _root;
            }
        }

        public static string DataDir
        {
            get { return Path.Combine(ProjectRoot, "Assets", "_Project", "Data"); }
        }

        public static string GoldenDir
        {
            get { return Path.Combine(ProjectRoot, "Assets", "_Project", "Tests", "Golden"); }
        }

        /// <summary>기준 결과 파일 하나를 읽는다 (Tests/Golden/).</summary>
        public static JObject Golden(string file)
        {
            string path = Path.Combine(GoldenDir, file);
            return (JObject)TableJson.Parse(File.ReadAllText(path));
        }

        /// <summary>16자리 16진수(double의 64비트, 큰 쪽 먼저)를 double로.</summary>
        public static double Bits(JToken hex)
        {
            return BitConverter.Int64BitsToDouble(Convert.ToInt64((string)hex, 16));
        }

        public static string BitsOf(double x)
        {
            return BitConverter.DoubleToInt64Bits(x).ToString("x16");
        }

        static string FindRoot()
        {
            foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            {
                if (string.IsNullOrEmpty(start)) continue;
                var d = new DirectoryInfo(start);
                while (d != null)
                {
                    if (Directory.Exists(Path.Combine(d.FullName, "Assets", "_Project"))) return d.FullName;
                    d = d.Parent;
                }
            }
            throw new DirectoryNotFoundException("프로젝트 맨 위(Assets/_Project가 있는 곳)를 찾지 못했다");
        }
    }
}
