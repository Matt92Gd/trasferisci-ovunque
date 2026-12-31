using System;
using System.IO;
using System.Text;
using System.Threading;

namespace TrasferisciOvunque
{
    /// <summary>
    /// Salva gli errori imprevisti in logs\errore_*.txt, così il programma può restare aperto
    /// e resta comunque scritto cosa è successo.
    /// </summary>
    public static class ErrorLog
    {
        private static int _salvati;

        public static string Save(string dove, Exception ex)
        {
            try
            {
                int n = Interlocked.Increment(ref _salvati);
                if (n > 50) return null; // un errore che si ripete non deve riempire il disco
                string baseDir = !string.IsNullOrEmpty(NativeStorage.ProgramDir) ? NativeStorage.ProgramDir : AppDomain.CurrentDomain.BaseDirectory;
                string dir = Path.Combine(baseDir, "logs");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "errore_" + DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "_" + n.ToString("D2") + ".txt");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Trasferisci Ovunque " + NativeStorage.Versione);
                sb.AppendLine("Quando: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                sb.AppendLine("Dove: " + dove);
                sb.AppendLine();
                sb.AppendLine(ex != null ? ex.ToString() : "(nessun dettaglio disponibile)");
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(true));
                return file;
            }
            catch
            {
                return null;
            }
        }
    }
}
