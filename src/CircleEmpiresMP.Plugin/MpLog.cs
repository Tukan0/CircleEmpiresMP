using System;
using System.IO;
using BepInEx.Logging;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public static class MpLog
    {
        private static ManualLogSource _bepLog;
        private static readonly object _fileLock = new object();
        private static string _logFilePath;
        private static bool _unityHooked;

        public static string LogFilePath => _logFilePath;

        public static void Init(ManualLogSource bepLog, string customLogPath)
        {
            _bepLog = bepLog;
            if (!string.IsNullOrEmpty(customLogPath))
            {
                _logFilePath = customLogPath;
            }
            else
            {
                string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "logs");
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                _logFilePath = Path.Combine(dir, "mp_" + pid + ".log");
            }

            try
            {
                string dir = Path.GetDirectoryName(_logFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_logFilePath, "=== CircleEmpiresMP log started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " ===\r\n");
            }
            catch (Exception ex)
            {
                if (_bepLog != null) _bepLog.LogWarning("Failed to initialize custom MP log file: " + ex.Message);
            }

            if (!_unityHooked)
            {
                _unityHooked = true;
                Application.logMessageReceived += OnUnityLog;
            }
        }

        private static void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                WriteLine("UNITY-" + type.ToString().ToUpperInvariant(), condition + (string.IsNullOrEmpty(stackTrace) ? "" : "\n" + stackTrace));
            }
        }

        public static void Info(string msg)
        {
            if (_bepLog != null) _bepLog.LogInfo(msg);
            WriteLine("INFO", msg);
        }

        public static void Warn(string msg)
        {
            if (_bepLog != null) _bepLog.LogWarning(msg);
            WriteLine("WARN", msg);
        }

        public static void Error(string msg)
        {
            if (_bepLog != null) _bepLog.LogError(msg);
            WriteLine("ERROR", msg);
        }

        private static void WriteLine(string level, string msg)
        {
            if (string.IsNullOrEmpty(_logFilePath)) return;
            try
            {
                lock (_fileLock)
                {
                    File.AppendAllText(_logFilePath, "[" + DateTime.Now.ToString("HH:mm:ss.fff") + "][" + level + "] " + msg + "\r\n");
                }
            }
            catch
            {
            }
        }

        public static void Shutdown()
        {
            if (_unityHooked)
            {
                _unityHooked = false;
                Application.logMessageReceived -= OnUnityLog;
            }
        }
    }
}
