using System;
using System.IO;
using System.Reflection;
using PriorityVolumes;
using UnityEditor;
using UnityEngine;

public static class CoopHostCameraTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Coop/Verification/Host Camera Movement")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play first");
        Directory.CreateDirectory("Verification");
        const string report = "Verification/host-camera.txt";
        File.WriteAllText(report, "");
        int count = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok)
                throw new Exception(text);
            count++;
            File.AppendAllText(report, "PASS " + text + "\n");
        };
        var go = EditorUtility.CreateGameObjectWithHideFlags("Host camera test", HideFlags.HideAndDontSave, typeof(CoopPrototype));
        var r = go.GetComponent<CoopPrototype>();
        var type = typeof(CoopPrototype);
        Action<string, object> set = (name, value) => type.GetField(name, Flags).SetValue(r, value);
        Func<Vector3> focus = () => (Vector3)type.GetField("focus", Flags).GetValue(r);
        Action<Vector3, bool, float, bool> pan = (input, fast, dt, blocked) => type.GetMethod("PanHostCamera", Flags).Invoke(r, new object[] { input, fast, dt, blocked });
        try
        {
            set("host", true);
            set("started", true);
            set("focus", Vector3.zero);
            var world = new CoopWorld { body = new Vector3(1, 2, 3), positions = new[] { Vector3.one }, order = new[] { 0 } };
            set("state", world);
            var before = JsonUtility.ToJson(world);
            pan(Vector3.up, false, 1, false);
            check(Vector3.Distance(focus(), Vector3.up * 10) < .001f, "E raises camera focus 10 units/sec");
            pan(Vector3.down, false, 1, false);
            check(focus().magnitude < .001f, "Q lowers camera focus");
            pan(Vector3.up, true, 1, false);
            check(Vector3.Distance(focus(), Vector3.up * 25) < .001f, "Shift raises at 25 units/sec");
            set("focus", Vector3.zero);
            set("yaw", 90f);
            set("pitch", 80f);
            pan(Vector3.up, false, 1, false);
            check(Vector3.Distance(focus(), Vector3.up * 10) < .001f, "Vertical motion stays world-up with rotated camera");
            set("focus", Vector3.zero);
            pan(Vector3.forward, false, 1, false);
            check(Vector3.Distance(focus(), Vector3.right * 10) < .001f, "WASD yaw-relative movement preserved");
            set("focus", Vector3.zero);
            pan(Vector3.one, false, 1, false);
            check(Mathf.Abs(focus().magnitude - 10) < .001f, "Combined horizontal/vertical input has bounded speed");
            set("focus", Vector3.zero);
            pan(Vector3.up, false, 1, true);
            check(focus() == Vector3.zero, "UI/typing/drag/preview/shortcut gate blocks vertical motion");
            pan(Vector3.up, false, 0, false);
            check(focus() == Vector3.zero, "Zero delta time does not move");
            pan(Vector3.zero, false, 1, false);
            check(focus() == Vector3.zero, "Opposing or absent inputs cancel");
            set("host", false);
            pan(Vector3.up, false, 1, false);
            check(focus() == Vector3.zero, "Explorer role cannot move Host camera");
            set("host", true);
            set("started", false);
            pan(Vector3.up, false, 1, false);
            check(focus() == Vector3.zero, "Before session start camera stays still");
            check(JsonUtility.ToJson(world) == before, "Camera movement leaves body, block positions and priority unchanged");
            File.AppendAllText(report, "TOTAL " + count + " passed\n");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
