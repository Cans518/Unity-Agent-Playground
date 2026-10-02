#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using X02Competition.Bootstrap;
using X02Competition.Robot;

// Run with Unity -batchmode -projectPath ... -executeMethod DebugHudVerification.Run.
// Uses real Play Mode lifecycle without requiring an external Agent or microphone.
[InitializeOnLoad]
public static class DebugHudVerification
{
    const string Pending = "X02.DebugHudVerification.Pending";
    const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    static DebugHudVerification()
    {
        if (SessionState.GetBool(Pending, false)) EditorApplication.update += VerifyWhenPlaying;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run this check in a separate batch editor.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Pending, true);
        EditorApplication.update -= VerifyWhenPlaying;
        EditorApplication.update += VerifyWhenPlaying;
        EditorApplication.EnterPlaymode();
    }

    static T Read<T>(DebugHud hud, string name) => (T)typeof(DebugHud).GetField(name, PrivateInstance).GetValue(hud);
    static string State(DebugHud hud, string name) => (string)typeof(DebugHud).GetProperty(name, PrivateInstance).GetValue(hud);
    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void VerifyWhenPlaying()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        EditorApplication.update -= VerifyWhenPlaying;
        SessionState.SetBool(Pending, false);
        GameObject root = null;
        GameObject replacement = null;
        var exitCode = 0;
        try
        {
            root = new GameObject("HUD lifecycle verification");
            root.SetActive(false);
            var launcher = root.AddComponent<CompetitionLauncher>();
            launcher.Mode = CompetitionLauncher.InputMode.TestClip;
            launcher.AutoBeginInput = false;
            launcher.Port = 0;
            root.SetActive(true); // Real Awake -> AddComponent<DebugHud> -> Initialize.
            var hud = launcher.Hud;
            var runtime = launcher.Runtime;
            Require(hud != null && runtime != null, "Launcher did not create HUD/runtime.");
            Require(hud.isActiveAndEnabled && hud.SceneViewport.width < 1 && hud.SceneViewport.height < 1,
                "Workbench must start active with a dedicated scene viewport.");
            VerifyIndicators(launcher, hud);

            runtime.OnAgentAsrText("round-1", false, "你好");
            Require(Read<string>(hud, "_asrText") == "你好", "ASR middle missing before Start.");
            typeof(DebugHud).GetField("_tab", PrivateInstance).SetValue(hud, 1);
            runtime.OnAgentAsrText("round-1", true, "你好，机器人");
            runtime.OnAgentLlmDelta("round-1", "item", "你好，");
            runtime.OnAgentLlmDelta("round-1", "item", "我在。");
            Require(Read<string>(hud, "_asrText") == "你好，机器人", "ASR final missing.");
            Require(Read<string>(hud, "_llmText") == "你好，我在。", "LLM streaming chunks not accumulated on the events tab.");

            hud.Initialize(launcher);
            hud.Initialize(launcher);
            var count = Read<int>(hud, "_eventCount");
            runtime.OnAgentError("round-1", 400, "test error");
            Require(Read<int>(hud, "_eventCount") == count + 1, "Repeated initialization duplicated handlers.");
            runtime.OnAgentInterrupt("round-1", "new_response", "");
            runtime.OnAgentLlmDelta("round-2", "item", "新回答");
            Require(Read<string>(hud, "_llmText") == "新回答", "New response retained previous reply.");

            hud.enabled = false;
            runtime.OnAgentAsrText("disabled", true, "不应接收");
            Require(Read<string>(hud, "_asrText") == "你好，机器人", "Disabled HUD leaked subscriptions.");
            hud.enabled = true;
            runtime.OnAgentAsrText("round-3", true, "重新启用");
            Require(Read<string>(hud, "_asrText") == "重新启用", "Re-enabled HUD did not subscribe.");
            count = Read<int>(hud, "_eventCount");
            runtime.OnAgentDisconnected();
            Require(Read<int>(hud, "_eventCount") == count + 1, "Disconnect event missing.");

            for (var i = 0; i < 60; i++) runtime.OnAgentInterrupt("flood", "interrupt-" + i, "");
            var lines = Read<List<string>>(hud, "_lines");
            Require(lines.Count == 48 && lines[0].Contains("interrupt-59"), "Event history limit/order incorrect.");
            runtime.OnAgentLlmDelta("long", "item", new string('x', 20000));
            Require(Read<string>(hud, "_llmText").Length <= 16001, "Subtitle memory is unbounded.");

            replacement = new GameObject("Replacement runtime");
            var next = replacement.AddComponent<VirtualRobotRuntime>();
            launcher.Runtime = next;
            hud.Initialize(launcher);
            runtime.OnAgentAsrText("old", true, "旧运行时");
            Require(Read<string>(hud, "_asrText") == "重新启用", "Old runtime subscription leaked.");
            next.OnAgentAsrText("new", true, "新运行时");
            Require(Read<string>(hud, "_asrText") == "新运行时", "Replacement runtime did not subscribe.");
            next.Bind(launcher.Server);
            typeof(VirtualRobotRuntime).GetMethod("HandleFrame", PrivateInstance).Invoke(next,
                new object[] { new[] { 0.1f } });
            Require(Read<string>(hud, "_asrPhase") == "正在收音" &&
                Read<string>(hud, "_asrText") == "" && Read<string>(hud, "_llmText") == "",
                "New recording did not reset stale transcript state.");
            typeof(VirtualRobotRuntime).GetMethod("CommitRecording", PrivateInstance).Invoke(next, null);
            Require(next.ResponsePending && Read<string>(hud, "_asrPhase") == "正在识别",
                "Cloud wait was not visible in the HUD.");
            var voiceEvent = (string)typeof(VirtualRobotRuntime).GetField("_activeEventId", PrivateInstance).GetValue(next);
            typeof(DebugHud).GetField("_lastActivity", PrivateInstance).SetValue(hud, -1f);
            next.OnAgentTtsDelta(voiceEvent, "test", new byte[2]);
            Require(Read<float>(hud, "_lastActivity") >= 0f, "TTS activity did not refresh the HUD.");
            next.OnAgentError(voiceEvent, 3102, "empty asr result");
            Require(!next.ResponsePending && Read<string>(hud, "_asrPhase") == "本轮识别未完成",
                "Empty ASR result left a stale pending HUD state.");
            UnityEngine.Object.DestroyImmediate(hud);
            next.OnAgentLlmDelta("after-destroy", "item", "safe");
            Debug.Log("DEBUG_HUD_VERIFICATION_PASSED: live status indicators, error acknowledgement, persistent workbench, ASR, LLM, background tab updates, deduplication, re-enable, disconnect, history bounds, replacement and destruction.");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            exitCode = 1;
        }
        finally
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            if (replacement != null) UnityEngine.Object.DestroyImmediate(replacement);
            EditorApplication.Exit(exitCode);
        }
    }

    static void VerifyIndicators(CompetitionLauncher launcher, DebugHud hud)
    {
        var runtime = launcher.Runtime;
        var previousInput = runtime.Input;
        var previousMotion = LocomotionRegistry.Agent;
        var input = new IndicatorInput();
        try
        {
            Require(State(hud, "ConnectionState") == "待连接" && State(hud, "InputState") == "已暂停",
                "Disconnected/paused indicators are incorrect.");
            Require(State(hud, "ActionState") == "未就绪", "A scene without a robot was incorrectly reported ready for actions.");
            runtime.Input = input;
            input.Begin();
            Require(State(hud, "InputState") == "输入就绪", "Running input without a connection was mislabeled as listening.");
            runtime.Bind(launcher.Server);
            Require(State(hud, "ConnectionState") == "已连接" && State(hud, "InputState") == "待语音接入",
                "Connection or missing-audio-owner indication is incorrect.");
            runtime.OnAgentLlmDelta("indicator-round", "reply", "indicator fixture");
            Require(State(hud, "DialogueState") == "处理中" && State(hud, "InputState") == "暂缓收音",
                "Response indicator mismatch: dialogue=" + State(hud, "DialogueState") + ", input=" + State(hud, "InputState") +
                ", pending=" + runtime.ResponsePending + ", streaming=" + runtime.Tts.IsStreamingActive +
                ", playing=" + runtime.Tts.Source.isPlaying);
            runtime.OnAgentTtsDelta("indicator-round", "audio", new byte[2]);
            Require(State(hud, "DialogueState") == "音频缓冲", "A buffered sample was incorrectly labeled as audible playback.");
            runtime.OnAgentInterrupt("indicator-round", "test", "");
            Require(State(hud, "DialogueState") == "待机", "Interrupt did not clear the active dialogue indication.");

            LocomotionRegistry.Agent = new IndicatorMotion(launcher.transform);
            launcher.Loco.Walk(1, null);
            Require(State(hud, "ActionState") == "执行中", "Movement was not reflected by the action light.");
            launcher.Loco.Stop();
            Require(State(hud, "ActionState") == "执行中", "Settling after stop was prematurely reported idle.");
            typeof(LocomotionCommander).GetMethod("FixedUpdate", PrivateInstance).Invoke(launcher.Loco, null);
            Require(State(hud, "ActionState") == "待命", "Settled movement stayed active in the indicator.");

            var select = typeof(DebugHud).GetMethod("SelectTab", PrivateInstance);
            select.Invoke(hud, new object[] { 0 });
            typeof(DebugHud).GetMethod("OnSkillState", PrivateInstance).Invoke(hud, new object[] { "walk", "failed" });
            Require(Read<int>(hud, "_unreadErrors") == 0, "Cancelled/replaced skills were misreported as unread faults.");
            runtime.OnAgentError("indicator-error", 400, "indicator fixture");
            Require(Read<int>(hud, "_unreadErrors") == 1, "Agent error did not create an unread notice.");
            var eventCount = Read<int>(hud, "_eventCount");
            typeof(DebugHud).GetField("_operationsScroll", PrivateInstance).SetValue(hud, new Vector2(0, 73));
            select.Invoke(hud, new object[] { 1 });
            Require(Read<int>(hud, "_unreadErrors") == 0 && Read<int>(hud, "_eventCount") == eventCount,
                "Acknowledging errors changed event history or left the notice active.");
            Require(Read<Vector2>(hud, "_operationsScroll").y == 73, "Information navigation reset the operations column.");
            select.Invoke(hud, new object[] { 0 });
            Require(Read<Vector2>(hud, "_operationsScroll").y == 73, "Returning to dialogue reset the operations column.");
            runtime.OnAgentDisconnected();
            Require(State(hud, "ConnectionState") == "待连接", "Disconnected light retained connected state.");
            input.End();
            Require(State(hud, "InputState") == "已暂停", "Paused input retained an active indicator.");
        }
        finally
        {
            runtime.Tts.Stop();
            runtime.Input = previousInput;
            LocomotionRegistry.Agent = previousMotion;
        }
    }

    sealed class IndicatorInput : IAudioInputSource
    {
        public bool IsRunning { get; private set; }
        public void Begin() { IsRunning = true; }
        public void End() { IsRunning = false; }
        public void DiscardPending() { }
        public bool TryReadFrame(out float[] frame) { frame = null; return false; }
    }

    sealed class IndicatorMotion : ILocomotionAgent
    {
        public IndicatorMotion(Transform root) { Root = root; }
        public Transform Root { get; }
        public float Vr { get; set; }
        public float Vd { get; set; }
        public float Wr { get; set; }
        public bool IsSupportPhase() => true;
        public bool SettleAtSupportPhase() => true;
        public bool IsSettled() => true;
        public void SetExternalCommand(bool active) { }
    }
}
#endif
