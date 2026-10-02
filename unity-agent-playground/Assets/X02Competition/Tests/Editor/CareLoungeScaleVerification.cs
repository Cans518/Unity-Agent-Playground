#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Checks rendered dimensions, including primitive mesh extents and cushion thickness.</summary>
public static class CareLoungeScaleVerification
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor.");
        EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity");
        var robot = GameObject.FindWithTag("robot");
        var robotHeight = Measure(robot.transform).size.y;
        if (Mathf.Abs(robotHeight - 1.3f) > 0.03f)
            throw new Exception("Robot no longer matches the 1.3 m reference: " + robotHeight);
        var lounge = GameObject.Find("CareLounge");
        var chairs = 0;
        var seats = 0;
        var sofas = 0;
        var tables = 0;
        foreach (var t in lounge.GetComponentsInChildren<Transform>())
        {
            switch (t.name)
            {
                case "Armchair":
                    Check(Measure(t).size.y, 1f, "Chair total height");
                    chairs++;
                    break;
                case "Seat":
                case "Seat cushion":
                    Check(Measure(t).max.y, 0.46f, "Seat top, including cushion");
                    seats++;
                    break;
                case "Supportive sofa":
                    Check(Measure(t).size.y, 0.95f, "Sofa total height");
                    Check(Measure(t).size.x, 2.08f, "Sofa width");
                    sofas++;
                    break;
                case "Table top":
                    Check(Measure(t).max.y, 0.44f, "Table surface height");
                    Check(Measure(t).size.y, 0.05f, "Cylinder tabletop thickness");
                    tables++;
                    break;
                case "Lounge sign backing":
                    Check(Measure(t).size.x, 1.3f, "Sign width");
                    break;
                case "Back right":
                    Check(Measure(t).size.y, 3f, "Room height");
                    break;
            }
        }
        if (chairs != 3 || seats != 6 || sofas != 1 || tables != 2)
            throw new Exception("Scale checks did not find all expected furniture.");
        Debug.Log("CARE_LOUNGE_SCALE_VERIFICATION_PASSED: robot=" + robotHeight.ToString("F4") +
            "m; chair=1.00m; sofa=0.95m; seats=0.46m; tabletops=0.44m; sign=1.30m wide; room=3.00m.");
    }

    static void Check(float actual, float expected, string label)
    {
        if (Mathf.Abs(actual - expected) > 0.001f)
            throw new Exception(label + ": expected " + expected + "m, got " + actual + "m.");
    }

    static Bounds Measure(Transform root)
    {
        var bounds = new Bounds();
        var found = false;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer is LineRenderer || renderer is ParticleSystemRenderer) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found) throw new Exception("No rendered geometry for " + root.name);
        return bounds;
    }
}
#endif
