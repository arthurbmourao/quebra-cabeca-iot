using System;
using System.IO;
using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// Writes what Unity logs (messages, warnings, errors with their stack) to a text file in the app folder of the device, so a problem on
    /// the headset can be read without adb: connect the Quest to the PC and open
    /// "Quest 3\Internal shared storage\Android\data\com.iotlab.quebracabecaiot\files\iotlab-log.txt". It only runs in a built player.
    /// The file starts over at every launch.
    /// </summary>
    public static class DeviceLog
    {
        public const string FileName = "iotlab-log.txt";
        private static StreamWriter writer;

        public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Start()
        {
            if (Application.isEditor || writer != null) return;
            try
            {
                writer = new StreamWriter(new FileStream(Path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
                writer.WriteLine($"{DateTime.Now:s} app {Application.version}, unity {Application.unityVersion}, {SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceType}");
                Application.logMessageReceived += OnLog;
            }
            catch (Exception)
            {
                writer = null; // no log is better than no app
            }
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (writer == null) return;
            writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [{type}] {message}");
            if (type == LogType.Exception || type == LogType.Error) writer.WriteLine(stack);
        }
    }
}