using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

// This is the only fixture compiled before the extension is installed.
public static class HoValidationInstaller
{
    static AddAndRemoveRequest request;

    public static void Install()
    {
        string list = Environment.GetEnvironmentVariable("HO_VALIDATION_ARCHIVES");
        if (!Application.isBatchMode || !File.Exists("HoValidationHost.txt") || !File.Exists(list))
            throw new InvalidOperationException("Use the disposable host created by validate_unity.py.");

        var files = File.ReadAllLines(list);
        if (files.Length == 0 || files.Any(p => !Path.IsPathRooted(p) || !File.Exists(p) || !p.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Expected absolute paths to Unity package tarballs.");

        request = Client.AddAndRemove(files.Select(p => "file:" + p.Replace('\\', '/')).ToArray(), Array.Empty<string>());
        EditorApplication.update += Poll;
    }

    static void Poll()
    {
        if (!request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status != StatusCode.Success)
        {
            Debug.LogError("[HoTest] UPM install failed. " + request.Error?.message);
            EditorApplication.Exit(1);
            return;
        }
        Debug.Log("[HoTest] UPM resolved " + string.Join(", ", request.Result.Select(p => p.packageId)));
        EditorApplication.Exit(0);
    }
}
