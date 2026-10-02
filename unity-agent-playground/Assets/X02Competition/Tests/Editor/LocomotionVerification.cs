#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;
using X02Competition.Robot;

/// <summary>Real-policy walk/stop verification, including the seconds after completion.</summary>
[InitializeOnLoad]
public static class LocomotionVerification
{
    const string Pending = "X2.LocomotionVerification.Pending";
    const string KeyboardMode = "X2.LocomotionVerification.Keyboard";
    static readonly string[] SkillCases =
        { "walk-1m", "walk-short", "interrupt", "release", "release-midstep", "release-nextstep", "turn" };
    static readonly string[] KeyboardCases =
        { "keyboard-forward", "keyboard-reverse", "keyboard-left", "keyboard-right",
          "keyboard-strafe-left", "keyboard-strafe-right", "keyboard-switch", "keyboard-tap" };
    static string[] Cases => SessionState.GetBool(KeyboardMode, false) ? KeyboardCases : SkillCases;
    static readonly List<string> Samples = new List<string>();
    static CompetitionLauncher _launcher;
    static X02newAgent _agent;
    static ArticulationBody _body;
    static string _phase;
    static int _case, _falls, _callbacks;
    static float _phaseStart, _lastSample, _maxTilt, _doneSpeed, _doneTilt;
    static double _deadline;
    static Vector3 _startPosition, _startForward;
    static bool _initialized, _finished, _completed;
    static bool IsReleaseCase => Cases[_case].StartsWith("release", StringComparison.Ordinal);
    static bool IsKeyboardCase => Cases[_case].StartsWith("keyboard", StringComparison.Ordinal);
    static KeyboardLocomotionProbe _keyboard;

    static LocomotionVerification()
    {
        if (SessionState.GetBool(Pending, false)) Subscribe();
    }

    public static void Run()
    {
        SessionState.SetBool(KeyboardMode, false);
        Begin();
    }

    public static void RunKeyboard()
    {
        SessionState.SetBool(KeyboardMode, true);
        Begin();
    }

    static void Begin()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("Use a separate batch editor.");
        EditorSceneManager.OpenScene("Assets/X02Competition/Scenes/scene.unity", OpenSceneMode.Single);
        var launcher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
        if (launcher == null) throw new Exception("Scene launcher missing.");
        launcher.Port = 0;
        launcher.AutoBeginInput = false;
        launcher.ShowDebugHud = false;
        launcher.Mode = CompetitionLauncher.InputMode.TestClip;
        SessionState.SetBool(Pending, true);
        Subscribe();
        EditorApplication.EnterPlaymode();
    }

    static void Subscribe()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (message.Contains("Episode reset: fall protection")) _falls++;
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception("Locomotion verification: " + message);
    }

    static void SetPhase(string phase)
    {
        _phase = phase;
        _phaseStart = Time.time;
        Debug.Log("[LocomotionVerification] case=" + Cases[_case] + " phase=" + phase);
    }

    static void OnDone(bool completed)
    {
        _callbacks++;
        _completed = completed;
        _doneSpeed = Vector3.ProjectOnPlane(_body.velocity, Vector3.up).magnitude;
        _doneTilt = Vector3.Angle(_body.transform.up, Vector3.up);
    }

    static void Tick()
    {
        if (_finished || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (!_initialized)
            {
                _launcher = UnityEngine.Object.FindObjectOfType<CompetitionLauncher>();
                _agent = UnityEngine.Object.FindObjectOfType<X02newAgent>();
                if (_launcher == null || _launcher.Loco == null || _agent == null ||
                    !LocomotionRegistry.Available) return;
                _body = _agent.GetComponentInChildren<ArticulationBody>();
                _launcher.Runtime.Input?.End();
                _launcher.Runtime.StatePublishInterval = 0;
                _agent.keyboard = false;
                _keyboard = _agent.gameObject.AddComponent<KeyboardLocomotionProbe>();
                _keyboard.Agent = _agent;
                _deadline = EditorApplication.timeSinceStartup + 300;
                Samples.Add("case,phase,time,vr,vd,wr,gait_phase,amplitude,speed,tilt,travel");
                _initialized = true;
                SetPhase("warmup");
            }

            Require(EditorApplication.timeSinceStartup < _deadline, "wall-clock timeout");
            Sample();
            Require(_falls == 0, Cases[_case] + " fell during " + _phase);
            float elapsed = Time.time - _phaseStart;
            if (_phase == "warmup")
            {
                if (elapsed < 2f) return;
                _callbacks = 0;
                _completed = false;
                _maxTilt = 0f;
                _startPosition = _body.transform.position;
                _startForward = Vector3.ProjectOnPlane(_body.transform.forward, Vector3.up).normalized;
                switch (Cases[_case])
                {
                    case "walk-1m": _launcher.Loco.Walk(1f, OnDone); break;
                    case "walk-short": _launcher.Loco.Walk(0.2f, OnDone); break;
                    case "interrupt": _launcher.Loco.Walk(5f, null); break;
                    case "release":
                    case "release-midstep":
                    case "release-nextstep":
                        _agent.externalCommandActive = true;
                        _agent.vr = 0.8f;
                        break;
                    case "turn": _launcher.Loco.Turn(90f, OnDone); break;
                }
                if (IsKeyboardCase) _keyboard.StartCase(Cases[_case]);
                SetPhase("moving");
                return;
            }

            if (_phase == "moving")
            {
                Require(elapsed < 40f, Cases[_case] + " never stopped");
                if (IsKeyboardCase && _keyboard.Finished)
                    SetPhase("stopping");
                else if (Cases[_case] == "interrupt" && elapsed >= 1.5f)
                {
                    _launcher.Loco.Stop(OnDone);
                    SetPhase("stopping");
                }
                else if (IsReleaseCase && elapsed >= 2f + 0.15f * (_case - 3))
                {
                    _agent.vr = 0f;
                    _agent.externalCommandActive = false;
                    SetPhase("stopping");
                }
                else if (_callbacks > 0)
                    SetPhase("observe");
                return;
            }

            if (_phase == "stopping")
            {
                Require(elapsed < 12f, Cases[_case] + " never settled");
                if (IsReleaseCase || IsKeyboardCase ? _agent.IsGaitSettled() : _callbacks > 0)
                    SetPhase("observe");
                return;
            }

            if (elapsed < 5f) return;
            float speed = Vector3.ProjectOnPlane(_body.velocity, Vector3.up).magnitude;
            float travel = Vector3.Dot(_body.transform.position - _startPosition, _startForward);
            Require(_maxTilt < 15f, Cases[_case] + " exceeded 15 degrees tilt: " + _maxTilt);
            Require(speed < 0.10f, Cases[_case] + " still moving after stop: " + speed);
            Require(_agent.IsGaitSettled(), Cases[_case] + " restarted its gait after completion");
            if (!IsReleaseCase && !IsKeyboardCase)
            {
                Require(_callbacks == 1 && _completed, "expected exactly one successful completion");
                Require(_doneSpeed < 0.10f && _doneTilt < 6f,
                    "reported done before physically stable: speed=" + _doneSpeed + " tilt=" + _doneTilt);
            }
            if (Cases[_case] == "walk-1m")
                Require(Mathf.Abs(travel - 1f) < 0.25f, "1m walk distance was " + travel);
            if (Cases[_case] == "walk-short")
                Require(Mathf.Abs(travel - 0.2f) < 0.15f, "short walk distance was " + travel);
            if (Cases[_case] == "turn")
            {
                float angle = Vector3.SignedAngle(_startForward,
                    Vector3.ProjectOnPlane(_body.transform.forward, Vector3.up), Vector3.up);
                Require(Mathf.Abs(angle - 90f) < 10f, "90 degree turn finished at " + angle);
            }
            if (IsKeyboardCase)
            {
                float angle = Vector3.SignedAngle(_startForward,
                    Vector3.ProjectOnPlane(_body.transform.forward, Vector3.up), Vector3.up);
                float sideways = Vector3.Dot(_body.transform.position - _startPosition,
                    Vector3.Cross(Vector3.up, _startForward));
                if (Cases[_case] == "keyboard-forward") Require(travel > 2f, "W did not walk forward");
                if (Cases[_case] == "keyboard-reverse") Require(travel < -0.3f, "S did not walk backward");
                if (Cases[_case] == "keyboard-left") Require(angle < -30f, "A did not turn left");
                if (Cases[_case] == "keyboard-right") Require(angle > 30f, "D did not turn right");
                if (Cases[_case] == "keyboard-strafe-left") Require(sideways < -0.2f, "Q did not move left");
                if (Cases[_case] == "keyboard-strafe-right") Require(sideways > 0.2f, "E did not move right");
                if (Cases[_case] == "keyboard-switch")
                    Require(_keyboard.AcceptedSegments == 4, "W/D/A/S switch did not execute all four directions");
            }
            Debug.Log($"[LocomotionVerification] PASS {Cases[_case]}: " +
                $"maxTilt={_maxTilt:F2}, travel={travel:F3}, finalSpeed={speed:F3}" +
                (_callbacks > 0 ? $", doneSpeed={_doneSpeed:F3}" : ""));
            _case++;
            if (_case == Cases.Length)
            {
                Debug.Log(SessionState.GetBool(KeyboardMode, false) ?
                    "KEYBOARD_LOCOMOTION_VERIFICATION_PASSED" : "LOCOMOTION_VERIFICATION_PASSED");
                Finish(0);
                return;
            }
            _keyboard.StopCase();
            _agent.EndEpisode();
            SetPhase("warmup");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    static void Sample()
    {
        float tilt = Vector3.Angle(_body.transform.up, Vector3.up);
        _maxTilt = Mathf.Max(_maxTilt, tilt);
        if (Time.fixedTime - _lastSample < 0.05f) return;
        _lastSample = Time.fixedTime;
        Samples.Add(string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2:F3},{3:F4},{4:F4},{5:F4},{6},{7:F3},{8:F4},{9:F3},{10:F4}",
            Cases[_case], _phase, Time.time, _agent.vr, _agent.vd, _agent.wr,
            _agent.CurrentGaitPhase, _agent.CurrentGaitAmplitude,
            Vector3.ProjectOnPlane(_body.velocity, Vector3.up).magnitude, tilt,
            Vector3.Dot(_body.transform.position - _startPosition, _startForward)));
    }

    static void Finish(int code)
    {
        _finished = true;
        SessionState.SetBool(Pending, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.diagnostics/locomotion"));
        Directory.CreateDirectory(output);
        File.WriteAllLines(Path.Combine(output, SessionState.GetBool(KeyboardMode, false) ?
            "keyboard-samples.csv" : "samples.csv"), Samples);
        if (_agent != null) _agent.enabled = false;
        if (Unity.MLAgents.Academy.IsInitialized) Unity.MLAgents.Academy.Instance.Dispose();
        _launcher?.Server?.Stop();
        Lightmapping.Cancel();
        EditorApplication.Exit(code);
    }
}

[DefaultExecutionOrder(-100)]
public sealed class KeyboardLocomotionProbe : MonoBehaviour
{
    static readonly System.Reflection.MethodInfo InputCommand = typeof(X02newAgent).GetMethod(
        "UpdateKeyboardStyleCommand", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
    public X02newAgent Agent;
    public bool Finished { get; private set; }
    public int AcceptedSegments { get; private set; }
    string _name;
    float _started;
    readonly bool[] _accepted = new bool[4];

    public void StartCase(string name)
    {
        _name = name;
        _started = Time.fixedTime;
        Finished = false;
        AcceptedSegments = 0;
        Array.Clear(_accepted, 0, _accepted.Length);
    }

    public void StopCase() { _name = null; }

    void FixedUpdate()
    {
        if (_name == null) return;
        float elapsed = Time.fixedTime - _started;
        float duration = _name == "keyboard-switch" ? 28f : _name == "keyboard-forward" ? 8f : 4f;
        Finished = elapsed >= duration;
        bool w = false, s = false, q = false, e = false, a = false, d = false;
        int segment = Mathf.Min(3, (int)(elapsed / 7f));
        if (!Finished)
        {
            switch (_name)
            {
                case "keyboard-forward": w = true; break;
                case "keyboard-reverse": s = true; break;
                case "keyboard-left": a = true; break;
                case "keyboard-right": d = true; break;
                case "keyboard-strafe-left": q = true; break;
                case "keyboard-strafe-right": e = true; break;
                case "keyboard-switch":
                    w = segment == 0; d = segment == 1; a = segment == 2; s = segment == 3;
                    break;
                case "keyboard-tap": w = elapsed % 0.8f < 0.15f; break;
            }
        }
        InputCommand.Invoke(Agent, new object[] { w, s, q, e, a, d, 0.4f });
        if (_name == "keyboard-switch" && !_accepted[segment] &&
            (w && Agent.vr > 0.1f || s && Agent.vr < -0.1f || a && Agent.wr < -0.1f || d && Agent.wr > 0.1f))
        {
            _accepted[segment] = true;
            AcceptedSegments++;
        }
    }
}
#endif
