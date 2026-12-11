using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace HouseOfGhosts.Training.EditorTools
{
    /// <summary>Marks a static, parameterless editor method that the development bridge may run by name.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TrainingBridgeCommandAttribute : Attribute
    {
        public readonly string Name;
        public TrainingBridgeCommandAttribute(string name) { Name = name; }
    }

    /// <summary>
    /// Optional development bridge so the Training Facility can be rebuilt, screenshotted and tested without
    /// clicking through menus. It is OFF unless the file Library/TrainingFacility/bridge.enabled exists
    /// (Library is not in git, so it never reaches teammates). When on, it reads Library/TrainingFacility/request.txt
    /// (one command per line, e.g. "refresh", "build", "screenshots", "tests"), runs the matching
    /// [TrainingBridgeCommand] methods and appends results to Library/TrainingFacility/bridge.log.
    /// Commands only touch Leo's folders. Delete bridge.enabled to switch it off.
    /// </summary>
    [InitializeOnLoad]
    public static class TrainingAgentBridge
    {
        public const string Folder = "Library/TrainingFacility";
        static readonly string EnabledFile = Path.Combine(Folder, "bridge.enabled");
        static readonly string RequestFile = Path.Combine(Folder, "request.txt");
        static readonly string LogFile = Path.Combine(Folder, "bridge.log");
        static double s_NextPoll;

        static TrainingAgentBridge()
        {
            if (!File.Exists(EnabledFile))
                return;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
            Log("bridge loaded (domain reload)");
        }

        public static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(LogFile, $"{DateTime.Now:HH:mm:ss} {message}\n");
            }
            catch (Exception) { }
            Debug.Log("[TrainingBridge] " + message);
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < s_NextPoll)
                return;
            s_NextPoll = EditorApplication.timeSinceStartup + 1.5;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!File.Exists(RequestFile))
                return;

            string[] commands;
            try
            {
                commands = File.ReadAllLines(RequestFile);
                File.Delete(RequestFile);
            }
            catch (Exception exception)
            {
                Log("could not read request: " + exception.Message);
                return;
            }

            for (var index = 0; index < commands.Length; index++)
            {
                var command = commands[index].Trim();
                if (command.Length == 0)
                    continue;
                if (command == "refresh")
                {
                    Log("refresh");
                    // Remaining commands wait for the next poll, after the recompile and domain reload.
                    var rest = commands.Skip(index + 1).Where(line => line.Trim().Length > 0).ToArray();
                    if (rest.Length > 0)
                        File.WriteAllLines(RequestFile, rest);
                    AssetDatabase.Refresh();
                    return;
                }
                Run(command);
            }
        }

        static void Run(string command)
        {
            var methods = TypeCache.GetMethodsWithAttribute<TrainingBridgeCommandAttribute>();
            foreach (var method in methods)
            {
                var attribute = method.GetCustomAttribute<TrainingBridgeCommandAttribute>();
                if (attribute == null || attribute.Name != command || !method.IsStatic || method.GetParameters().Length != 0)
                    continue;
                Log("run " + command);
                try
                {
                    var result = method.Invoke(null, null);
                    Log($"done {command}{(result != null ? ": " + result : string.Empty)}");
                }
                catch (Exception exception)
                {
                    var inner = exception is TargetInvocationException && exception.InnerException != null ? exception.InnerException : exception;
                    Log($"FAILED {command}: {inner}");
                }
                return;
            }
            Log("unknown command " + command);
        }

        [TrainingBridgeCommand("ping")]
        static string Ping() => $"Unity {Application.unityVersion}, scene '{UnityEngine.SceneManagement.SceneManager.GetActiveScene().path}'";
    }
}
