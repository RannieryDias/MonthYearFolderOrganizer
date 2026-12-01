using System;
using System.IO;
using System.Text;
using System.Threading;

namespace MothYearFolderOrganizerFront
{
    public enum LogLevel
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3
    }

    public class LogService : IDisposable
    {
        private readonly string _logDirectory;
        private string _logFilePath;
        private readonly LogLevel _minimumLevel;
        private readonly int _maxLogFiles;
        private readonly int _maxFileSizeBytes;
        private readonly object _lock = new object();
        private StreamWriter _writer;
        private DateTime _currentLogDate;
        private long _currentFileSize;
        private bool _disposed;

        public LogService(string baseDirectory = null, LogLevel minimumLevel = LogLevel.Info, int maxLogFiles = 7, int maxFileSizeMB = 10)
        {
            _minimumLevel = minimumLevel;
            _maxLogFiles = maxLogFiles;
            _maxFileSizeBytes = maxFileSizeMB * 1024 * 1024;

            baseDirectory ??= Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            _logDirectory = Path.Combine(baseDirectory, "Logs");
            Directory.CreateDirectory(_logDirectory);

            _currentLogDate = DateTime.Now.Date;
            _logFilePath = GetLogFilePath(_currentLogDate);
            OpenLogFile();
            CleanOldLogs();
        }

        public event Action<string, LogLevel> LogWritten;

        public void Log(LogLevel level, string message, Exception exception = null)
        {
            if (level < _minimumLevel || _disposed)
                return;

            var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var levelStr = level.ToString().ToUpperInvariant();
            var threadId = Thread.CurrentThread.ManagedThreadId;

            var sb = new StringBuilder();
            sb.Append($"[{timestamp}] [{levelStr}] [Thread:{threadId}] {message}");

            if (exception != null)
            {
                sb.AppendLine();
                sb.Append($"  Exception: {exception.GetType().Name}: {exception.Message}");
                sb.AppendLine();
                sb.Append($"  StackTrace: {exception.StackTrace}");
            }

            var logEntry = sb.ToString();

            lock (_lock)
            {
                CheckAndRotateLogFile();
                _writer?.WriteLine(logEntry);
                _writer?.Flush();
                _currentFileSize += Encoding.UTF8.GetByteCount(logEntry + Environment.NewLine);
            }

            LogWritten?.Invoke(logEntry, level);
        }

        public void Debug(string message) => Log(LogLevel.Debug, message);
        public void Info(string message) => Log(LogLevel.Info, message);
        public void Warning(string message) => Log(LogLevel.Warning, message);
        public void Error(string message, Exception exception = null) => Log(LogLevel.Error, message, exception);

        private void OpenLogFile()
        {
            _writer = new StreamWriter(_logFilePath, true, Encoding.UTF8)
            {
                AutoFlush = true
            };
            _currentFileSize = new FileInfo(_logFilePath).Length;
        }

        private void CheckAndRotateLogFile()
        {
            var today = DateTime.Now.Date;
            if (today != _currentLogDate || _currentFileSize >= _maxFileSizeBytes)
            {
                _writer?.Dispose();
                _currentLogDate = today;
                _logFilePath = GetLogFilePath(_currentLogDate);
                OpenLogFile();
                CleanOldLogs();
            }
        }

        private string GetLogFilePath(DateTime date)
        {
            return Path.Combine(_logDirectory, $"organizer_{date:yyyy-MM-dd}.log");
        }

        private void CleanOldLogs()
        {
            try
            {
                var logFiles = new DirectoryInfo(_logDirectory).GetFiles("organizer_*.log");
                Array.Sort(logFiles, (a, b) => b.LastWriteTime.CompareTo(a.LastWriteTime));

                for (int i = _maxLogFiles; i < logFiles.Length; i++)
                {
                    try { logFiles[i].Delete(); }
                    catch { /* Ignore delete errors */ }
                }
            }
            catch { /* Ignore cleanup errors */ }
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                lock (_lock)
                {
                    _writer?.Dispose();
                    _writer = null;
                }
            }
        }
    }
}