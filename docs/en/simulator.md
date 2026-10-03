# X2 simulator · portable executable

[中文](../zh-CN/simulator.md) | **English** | [Français](../fr/simulator.md)

The Windows simulator is distributed as a single EXE. It displays a persistent debug workbench and a separate scene viewport, and listens on `127.0.0.1:9002`. Test skills in the Operations panel. Voice conversations require the separate [Python agent](../../example/x2_agent/docs/en/README.md).

On first launch, Unity resources are extracted under `%LOCALAPPDATA%\UnityPortable`; subsequent launches reuse the cache. The simulator runs without Unity or Python installed. Configure the agent's dependencies and credentials separately.

## Runtime

Normal desktop launches use a **2400×1440** window, reduced and centred within the available desktop area on smaller displays. The window remains resizable, with larger body text, buttons and status labels. Explicit `-screen-width`, `-screen-height` or window-mode arguments take precedence.

The Windows title and interface heading are **X2 养老仿真工作台**. The native caption is hidden; the interface provides minimize, maximize/restore and close buttons at the top right. Drag the heading to move the window, double-click it to maximize/restore, or drag a window edge to resize.

The title bar uses the application icon and groups the name, day/night selector and window controls, wrapping into two rows in narrow windows. **日间 / 夜间** switches the interface palette together with scene lighting, sky, window scenery and interior lamps. Night mode retains warm room and reading lights; lighting fades smoothly, daylight restores the original settings, and the selection is remembered across launches.

| Item | Value |
|---|---|
| OS | Windows 10/11 x64, system .NET Framework 4.x |
| Voice devices | Microphone and speakers; skill buttons do not require a microphone |
| Local endpoint | `ws://127.0.0.1:9002/api/V1/open-portal/app/wss/agent-sdk` |
| Authentication | Clients send HMAC signatures; enforcement depends on the Unity build configuration |
| Sessions | Eight by default; console priority is fixed highest, other priorities are adjustable |

Keep the window open during voice tests. If minimizing it causes audio or network problems, restore it before troubleshooting. Debug buttons can trigger skills without an agent. The current voice flow is half-duplex.

## Start from the EXE

1. Download the portable EXE and matching checksum from [GitHub Releases](https://github.com/Cans518/Unity-Agent-Playground/releases). Binaries are not included in the source repository. Unity and Python are not required just to run the simulator.
2. For the console launcher, save the EXE locally as `exe/x2模拟器.exe`. Run `Get-FileHash -LiteralPath 'exe/x2模拟器.exe' -Algorithm SHA256` at the repository root and compare with the downloaded checksum. You can also launch the portable EXE from another directory.
3. Open the EXE, wait for the workbench, then inspect status or test skills in the Operations panel.
4. To connect the example Agent, run from the repository root:

```powershell
python -m pip install -r example/x2_agent/requirements.txt
python example/x2_agent/demo.py
```

`state=online` confirms the connection. The demo uses fixed text and supplied audio without cloud services. For real conversations, configure credentials using `.env.example` as described in the [Agent guide](../../example/x2_agent/docs/en/README.md), stop the demo, and run `python example/x2_agent/agent.py`. Close the window to stop the simulator; Ctrl+C stops the Agent.

## Startup and running screenshots

The portable startup window shows resource preparation, file verification and opening the workbench. Progress reflects the current extraction or verification step. A valid cache skips extraction; damaged resources are prepared again automatically. Cancel with “取消启动”, Esc or the window's close button; the launcher finishes cleanup before closing.

![Actual portable simulator startup window with preparation, verification and workbench stages](../images/startup-window.png)

Before a client connects, the left panel shows “从这里开始” (start here). “试试挥手” tries a wave without an Agent; voice conversations need a separately configured Agent. Once connected, the panel displays recognition text and replies.

![Actual Windows daytime workbench with first-run guidance, robot scene and controls](../images/workbench-day.png)

The title-bar “日间 / 夜间” control switches both the interface palette and scene lighting.

![Actual Windows night-mode workbench with a dark interface and warm room lighting](../images/workbench-night.png)

These are unmodified window captures from a Windows build of the current source, rather than generated mockups. The runtime interface is Chinese. See the [image record](../images/README.md) for capture details.

## Camera views

The light-themed Interaction Console (“交互控制台”) separates information, scene and operations into three columns. The Information panel (“运行信息”) shows client connection, audio input, dialogue processing and motion/gestures using lights plus text. Green means ready or active, amber means waiting or processing, and grey means idle, paused or unavailable. Agent errors and response timeouts produce an unread notice; opening Events acknowledges it without deleting the history.

Conversation and Events in the left panel show transcripts and the latest 48 entries. The scene is in the centre. The always-visible Operations panel (“操作控制”) on the right contains audio input, camera, movement, gesture and expression controls. Both panels scroll independently; changing information tabs does not move the controls. **F1** returns to Conversation on the left. Narrow windows place both panels below the scene, stacking them vertically at smaller widths without overlap.

The scene is a senior-care lounge with light oak flooring, a window-side reading area, armrest seating, tea tables and plants. The centre remains open for robot movement. Furniture is visual scenery without collision or automatic obstacle avoidance; assets are in `Assets/SceneEnvironment/CareLounge/`.

The scene uses 1 Unity unit per metre, with the 1.3-metre robot as its scale reference. Chairs are 1.00 metre tall and the sofa is 0.95 metre tall; both seat surfaces are 0.46 metre high. Tea-table surfaces are 0.44 metre high. Heights are measured from the furniture base and include cushion or tabletop thickness.

Press **C** to cycle views, or use the camera buttons in the Operations panel:

| Key | View | Behavior |
|---|---|---|
| F2 | Overview | Keeps the start and current position in view, zooming out as needed |
| F3 | Front follow (default) | Allows some visible movement before following; preserves a fixed world heading |
| F4 | Side follow | Shows gait, travel and turns from the side |
| F5 | Free orbit | Hold the right mouse button over the scene to orbit; use the wheel to change distance |

In every view, use the wheel over the scene to zoom in or out and drag with the left or middle mouse button to pan. Right-drag enters free orbit from the current heading, without requiring F5 first. Drags must begin inside the viewport; scrolling either side panel does not zoom the scene. **Home** or “重置视角” restores the current preset and automatic full-body framing. “拉近 / 拉远” buttons also adjust distance. Manual zoom allows close-up detail; follow views retain ground references and a small movement dead zone.

**W/S** moves forward/backward, **A/D** turns left/right, and **Q/E** moves sideways. Releasing a key decelerates to a stop. Changing direction first waits for a stable stop, then executes the direction still held. Keyboard command limits are 0.8 m/s forward, 0.4 m/s backward, 0.3 m/s sideways and 0.6 rad/s turning; the gait policy determines actual velocity.

The expression display follows the front surface of the head, with rounded edges, soft cyan artwork, subtle neutral blinking and smooth speech mouth motion. It rotates with the head and respects normal scene occlusion.

## Editing and building

See the [Unity guide](unity.md) to change scenes, cameras, skills or the gateway. Editor Play mode uses the same shortcuts and agent commands. Close the portable EXE before entering Play to avoid a port conflict.

Unity Build produces a complete directory containing the application and its resources. Use the [portable packager](../../tools/unity-packager/README.md) to package that directory as a single EXE.
