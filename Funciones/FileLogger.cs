using System;
using System.IO;
using System.Threading;

namespace DashboardApi.Funciones
{
    public static class FileLogger
    {
        private static readonly ReaderWriterLockSlim _lock = new ReaderWriterLockSlim();

        public static void Log(string mensaje, string tipo = "INFO")
        {
            _lock.EnterWriteLock();
            try
            {
                // Crea la carpeta "Logs" en la raíz del proyecto / servidor
                string folderPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                // Genera un archivo diario: p. ej., log_2026-09-11.txt
                string filePath = Path.Combine(folderPath, $"log_{DateTime.Now:yyyy-MM-dd}.txt");

                string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{tipo}] {mensaje}{Environment.NewLine}";

                File.AppendAllText(filePath, logLine);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"No se pudo escribir el log: {ex.Message}");
            }
            finally
            {
                _lock.ExitWriteLock();
            }
        }
    }
}