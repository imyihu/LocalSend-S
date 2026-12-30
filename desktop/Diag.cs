
namespace LSApple
{
    static class Diag
    {
        public static bool On;
        static readonly object _lk = new object();
        public static string FilePath = "";
        public static void W(string s)
        {
            if (!On) return;
            try
            {
                lock (_lk)
                {
                    System.IO.File.AppendAllText(FilePath, System.DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n");
                }
            }
            catch { }
        }
    }
}
