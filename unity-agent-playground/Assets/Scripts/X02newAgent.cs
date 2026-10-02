using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgentsExamples;
using Unity.MLAgents.Sensors;
using Random = UnityEngine.Random;
using System.Collections.Generic;
using System.IO;
using Unity.Sentis;
using System.Threading.Tasks;

public class X02newAgent : Agent
{
    int tp = 0;
    int tt = 0;

    public bool fixbody = false;
    public bool train;
    public bool keyboard = false;
    float uf1 = 0;
    float uf2 = 0;
    float[] u = new float[12] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
    float[] utotal = new float[12] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
    int T1 = 50;
    int tp0 = 0;
    
    Transform body;
    public int ActionNum;

    List<float> P0 = new List<float>();
    List<float> W0 = new List<float>();
    readonly List<float> _topologyProbePositions = new List<float>();
    readonly List<float> _topologyProbeVelocities = new List<float>();
    List<Transform> bodypart = new List<Transform>();
    Vector3 pos0;
    Quaternion rot0;
    ArticulationBody[] arts = new ArticulationBody[40];
    ArticulationBody[] acts = new ArticulationBody[20];
    ArticulationBody[] arms = new ArticulationBody[10];
    GameObject robot;

    float[] kb = new float[12] { 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 };
    public float vr = 0;
    public float wr = 0;
    public float vd = 0;
    // 外部命令接管（X02Competition LocomotionCommander 经桥接写入 vr/vd/wr）：
    // true 时跳过键盘每帧归零，避免覆盖外部运动指令
    [HideInInspector] public bool externalCommandActive = false;

    [Header("Locomotion transition")]
    [Min(0.05f)] public float gaitStartBlendSeconds = 0.30f;
    [Min(0.05f)] public float gaitStopBlendSeconds = 0.80f;
    [Min(0f)] public float standCommandDeadband = 0.01f;
    [Min(0.1f)] public float commandLinearAcceleration = 0.8f;
    [Min(0.1f)] public float stopLinearDeceleration = 0.6f;
    float _policyForwardCommand;
    float _policyLateralCommand;
    float _policyTurnCommand;
    bool _brakingTranslation;
    float _stopBrakeStableTime;
    float _gaitAmplitude;
    float _nextRuntimeGaitTelemetryTime;
    bool _automaticReverseHeld;
    float _automaticReverseTarget = 0.4f;
    Vector3 _keyboardDirection;

    public float CurrentGaitAmplitude => _gaitAmplitude;
    public int CurrentGaitPhase => tp;

    [Header("Domain Randomization")]
    public bool randomizeFriction = true;
    public Vector2 frictionRange = new Vector2(0.1f, 1.25f);
    public bool randomizeBaseMass = true;
    public Vector2 baseMassDeltaRange = new Vector2(-1f, 3f);
    public bool pushRobots = true;
    public float pushIntervalSeconds = 5f;
    public float maxPushVelocity = 1.5f;

    Collider[] _colliders;
    float _baseMass;
    float _articulationMass;
    float _pushTimer;
    [Header("Observation Noise")]
    public bool addNoise = true;
    public float gravityNoise = 0.05f;
    public float angularVelNoise = 0.05f;
    public float jointPosNoise = 0.01f;
    public float jointVelNoise = 0.075f;

    public override void Initialize()
    {
        arts = this.GetComponentsInChildren<ArticulationBody>();
        _articulationMass = 0f;
        foreach (var link in arts) _articulationMass += link.mass;
        ActionNum = 0;
        int armnum = 0;
        for (int k = 0; k < arts.Length; k++)
        {
            if(arts[k].jointType.ToString() == "RevoluteJoint")
            {
                string jointName = arts[k].gameObject.name.ToLower();
                if (jointName.Contains("hip") || jointName.Contains("knee") || jointName.Contains("ankle"))
                {
                    acts[ActionNum] = arts[k];
                    ActionNum++;
                }
            }
            if(arts[k].jointType.ToString() == "RevoluteJoint")
            {
                string jointName = arts[k].gameObject.name.ToLower();
                if (jointName.Contains("shoulder") || jointName.Contains("elbow") || jointName.Contains("wrist"))
                {
                    //arms[armnum] = arts[k];
                    armnum++;
                }
            }
        }
        ActionNum = 12;
        body = arts[0].GetComponent<Transform>();
        pos0 = body.position;
        rot0 = body.rotation;
        _baseMass = arts[0].mass;
        _colliders = GetComponentsInChildren<Collider>();
        arts[0].GetJointPositions(P0);
        arts[0].GetJointVelocities(W0);
       
    }

    private bool _isClone = false; 
    void Start()
    {
        Time.fixedDeltaTime = 0.01f;    
        
        int numrob=1;
        if(train)numrob=32;//2048;//512;
        if (!_isClone) 
        {
            for (int i = 1; i < numrob; i++)
            {
                GameObject clone = Instantiate(gameObject); 
                clone.name = $"{name}_Clone_{i}"; 
                clone.GetComponent<X02newAgent>()._isClone = true; 
            }
        }
    }
    void ChangeLayerRecursively(GameObject obj, int targetLayer)
    {
        obj.layer = targetLayer;
        foreach (Transform child in obj.transform)ChangeLayerRecursively(child.gameObject, targetLayer);
    }

    public override void OnEpisodeBegin()
    {
        // A teleported episode must not resume an upper-body trajectory from the previous pose.
        GetComponentInChildren<X02Competition.Robot.GesturePlayer>()?.ResetToRest();
        _automaticReverseHeld = false;
        _keyboardDirection = Vector3.zero;
        tp = 0;
        tt = 0;
        for (int i = 0; i< 12; i++) u[i] = 0;
        
        Quaternion randRot = rot0;
        //if(train)randRot = rot0 * Quaternion.Euler(0, Random.Range(-180f,180f), 0);
        float px=0;
        float pz=0;
        if(train)
        {
            //px = Random.Range(-2f,2f);
            //pz = Random.Range(-2f,2f);
        }
        
        Vector3 randPos = new Vector3(pos0[0]+px, pos0[1], pos0[2]+pz);
        if (fixbody) arts[0].immovable = true;
        if (!fixbody)
        {
            arts[0].TeleportRoot(randPos, randRot);
            arts[0].velocity = Vector3.zero;
            arts[0].angularVelocity = Vector3.zero;
            EnsureArticulationResetCacheMatchesTopology();
            arts[0].SetJointPositions(P0);
            arts[0].SetJointVelocities(W0);
        }

        vr=0;
        vd=0;
        wr=0;
        if(train && Random.Range(0,3)==0)
        {
            int a = Random.Range(0,2);
            vr = Random.Range(0.5f,1.2f)*a + Random.Range(-1.0f,-0.4f)*(1-a);
            //vr = 1;//Random.Range(0.6f,1.5f);
        }
        else if(train && Random.Range(0,3)==0) vd = Random.Range(0.3f,0.6f)*(Random.Range(0,2)*2-1);
        else if(train && Random.Range(0,2)==0) wr = Random.Range(0.6f,1.2f)*(Random.Range(0,2)*2-1);
 
        if(keyboard)
        {
            vr=0;
            vd=0;
            wr=0;
        }
        _policyForwardCommand = vr;
        _policyLateralCommand = vd;
        _policyTurnCommand = wr;
        _brakingTranslation = false;
        _stopBrakeStableTime = 0f;
        // The original X02new stand branch uses zero gait amplitude when all
        // motion commands are zero. Start an idle runtime episode in that same
        // standing state; training episodes with a sampled command start in gait.
        _gaitAmplitude = MotionCommandMagnitude() <= standCommandDeadband ? 0f : 40f;

        // Domain randomization belongs to training only. Applying it in the
        // live task changes traction and base inertia after every fall/reset.
        if(train && randomizeFriction) RandomizeFriction();
        if(train && randomizeBaseMass) RandomizeBaseMass();
        _pushTimer = 0f;
    }

    void EnsureArticulationResetCacheMatchesTopology()
    {
        _topologyProbePositions.Clear();
        _topologyProbeVelocities.Clear();
        arts[0].GetJointPositions(_topologyProbePositions);
        arts[0].GetJointVelocities(_topologyProbeVelocities);

        if (P0.Count == _topologyProbePositions.Count &&
            W0.Count == _topologyProbeVelocities.Count)
            return;

        int previousPositionCount = P0.Count;
        int previousVelocityCount = W0.Count;
        P0.Clear();
        W0.Clear();
        P0.AddRange(_topologyProbePositions);
        W0.AddRange(_topologyProbeVelocities);
        Debug.LogWarning(
            $"[X02Agent] Articulation topology changed after initialization; " +
            $"reset cache refreshed from position/velocity " +
            $"{previousPositionCount}/{previousVelocityCount} to {P0.Count}/{W0.Count}.",
            this);
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        //sensor.AddObservation(ApplyVectorNoise(body.InverseTransformDirection(Vector3.down), gravityNoise));
        sensor.AddObservation(EulerTrans(body.eulerAngles[0])*3.14f/180f);
        sensor.AddObservation(EulerTrans(body.eulerAngles[2])*3.14f/180f);
        sensor.AddObservation(ApplyVectorNoise(body.InverseTransformDirection(arts[0].angularVelocity), angularVelNoise));
        sensor.AddObservation(body.InverseTransformDirection(arts[0].velocity));
        for (int i = 0; i < ActionNum; i++)
        {
            sensor.AddObservation(ApplyNoise(acts[i].jointPosition[0], jointPosNoise));
            sensor.AddObservation(ApplyNoise(acts[i].jointVelocity[0], jointVelNoise));
        }
        sensor.AddObservation(train ? vr : _policyForwardCommand);
        sensor.AddObservation(train ? vd : _policyLateralCommand);
        sensor.AddObservation(train ? wr : _policyTurnCommand);
        sensor.AddObservation(Mathf.Sin(3.14f * 1 * tp / T1));
        sensor.AddObservation(Mathf.Cos(3.14f * 1 * tp / T1));
    }
    float EulerTrans(float angle)
    {
        angle = angle % 360f;
        if (angle > 180f)angle -= 360f;
        else if (angle < -180f)angle += 360f;
        return angle;
    }
    public override void OnActionReceived(ActionBuffers actionBuffers)
    {
        for (int i = 0; i < 12; i++) utotal[i] = 0;
        var continuousActions = actionBuffers.ContinuousActions;
        var kk = 0.9f;
        kb = new float[12] { 40, 30, 10, 40, 40, 30,   40, 30, 10, 40, 40, 30};
        
        for (int i = 0; i < ActionNum; i++)
        {
            u[i] = u[i] * kk + (1 - kk) * continuousActions[i];
            utotal[i] = 1 * kb[i] * u[i];
        }
        

        int[] idx = new int[6] { -1, -4, -5, -7, -10, -11 };
        T1 = 30;
        float d0 = 10;
        float dh = _gaitAmplitude;
        if(train && tt>T1*25)
        {
            vr=0;
            vd=0;
            wr=0;
        }
        
        utotal[Mathf.Abs(idx[0]) - 1] += (dh * uf1 + d0) * Mathf.Sign(idx[0]);
        utotal[Mathf.Abs(idx[1]) - 1] -= 2 * (dh * uf1 + d0) * Mathf.Sign(idx[1]);
        utotal[Mathf.Abs(idx[2]) - 1] += (dh * uf1 + d0) * Mathf.Sign(idx[2]);
        utotal[Mathf.Abs(idx[3]) - 1] += (dh * uf2 + d0) * Mathf.Sign(idx[3]);
        utotal[Mathf.Abs(idx[4]) - 1] -= 2 * (dh * uf2 + d0) * Mathf.Sign(idx[4]);
        utotal[Mathf.Abs(idx[5]) - 1] += (dh * uf2 + d0) * Mathf.Sign(idx[5]);

        //utotal[1] = Mathf.Clamp(utotal[1], -200f, 0f);
        //utotal[7] = Mathf.Clamp(utotal[7], 0f, 200f);
        for (int i = 0; i < ActionNum; i++) SetJointTargetDeg(acts[i], utotal[i]);

        //float[] uarm = new float[10] { Mathf.Clamp(vr,0,3)*20*Mathf.Sin(3.14f * 1 * tp / T1), -10, 0, 80, 0,      -Mathf.Clamp(vr,0,3)*20*Mathf.Sin(3.14f * 1 * tp / T1), 10, 0, 80, 0 };
        //for (int i = 0; i < 10; i++) SetJointTargetDeg(arms[i], uarm[i]);
    }
    void SetJointTargetDeg(ArticulationBody joint, float x)
    {
        var drive = joint.xDrive;
        drive.stiffness = 200f;//80f;
        drive.damping = 10f;//4f;
        //drive.forceLimit = 300f;
        drive.target = x;
        joint.xDrive = drive;
    }
    public override void Heuristic(in ActionBuffers actionsOut)
    {
        
    }

    // Compatibility API used by X02TargetNavigationController. Keep these
    // checks aligned with this gait's existing phase counter and stand rule;
    // do not change the new policy's observations or action-to-joint mapping.
    public bool IsGaitSupportPhase(int toleranceSteps = 1)
    {
        int halfCycle = Mathf.Max(1, T1);
        int cycle = halfCycle * 2;
        int phase = ((tp % cycle) + cycle) % cycle;
        int tolerance = Mathf.Clamp(toleranceSteps, 0, Mathf.Max(1, halfCycle / 4));
        return phase <= tolerance ||
               Mathf.Abs(phase - halfCycle) <= tolerance ||
               phase >= cycle - tolerance;
    }

    public bool SettleGaitAtSupportPhase(int toleranceSteps = 1)
    {
        if (!IsGaitSupportPhase(toleranceSteps))
            return false;

        vr = 0f;
        vd = 0f;
        wr = 0f;
        return true;
    }

    public bool IsGaitSettled(float maximumAmplitude = 1f)
    {
        return MotionCommandMagnitude() <= standCommandDeadband &&
               Mathf.Max(Mathf.Abs(vr), Mathf.Abs(vd), Mathf.Abs(wr)) <= standCommandDeadband &&
               _gaitAmplitude <= Mathf.Max(0f, maximumAmplitude) &&
               body != null &&
               Vector3.ProjectOnPlane(arts[0].velocity, Vector3.up).magnitude <= 0.08f &&
               arts[0].angularVelocity.magnitude <= 0.2f &&
               Vector3.Angle(body.up, Vector3.up) <= 5f;
    }

    public void SetAutomaticReverseHeld(bool held, float targetMagnitude = 0.4f)
    {
        _automaticReverseHeld = held;
        _automaticReverseTarget = Mathf.Clamp(targetMagnitude, 0.4f, 1f);
    }

    void FixedUpdate()
    {
        if (keyboard && !externalCommandActive)
        {
            UpdateKeyboardStyleCommand(
                Input.GetKey(KeyCode.W),
                Input.GetKey(KeyCode.S),
                Input.GetKey(KeyCode.Q),
                Input.GetKey(KeyCode.E),
                Input.GetKey(KeyCode.A),
                Input.GetKey(KeyCode.D),
                0.4f);
        }
        else if (_automaticReverseHeld && !externalCommandActive)
            UpdateKeyboardStyleCommand(false, true, false, false, false, false,
                                       _automaticReverseTarget);

        UpdateStoppingBrake();
        UpdatePolicyCommands();
        UpdateGaitAmplitude();

        tp++;
        if (tp > 0 && tp <= T1)
        {
            tp0 = tp;
            uf1 = (-Mathf.Cos(3.14f * 2 * tp0 / T1) + 1f) / 2f;
            uf2 = 0;
        }
        if (tp > T1 && tp <= 2 * T1)
        {
            tp0 = tp - T1;
            uf1 = 0;
            uf2 = (-Mathf.Cos(3.14f * 2 * tp0 / T1) + 1f) / 2f;
        }
        if (tp >= 2 * T1) tp = 0;

        tt++;
        float uSumAbs = 0f;
        for (int i = 0; i < u.Length; i++) uSumAbs += Mathf.Abs(u[i]);
        var u_penalty = -1f * uSumAbs;
        var vel = body.InverseTransformDirection(arts[0].velocity);
        var wel = body.InverseTransformDirection(arts[0].angularVelocity);
        LogRuntimeGaitTelemetry(vel, wel);
        var live_reward = 1f;
        var ori_reward1 = -0.1f * Mathf.Abs(EulerTrans(body.eulerAngles[0]));
        var ori_reward2 = -0.1f * Mathf.Abs(EulerTrans(body.eulerAngles[2]));
        var wel_reward = 1 - 2*Mathf.Abs(wel[1] - _policyTurnCommand);
        var vel_reward = 1 - 2*Mathf.Abs(vel[2] - _policyForwardCommand) - 2*Mathf.Abs(vel[0]-_policyLateralCommand)- 1*Mathf.Abs(vel[1]);
        var reward = live_reward + (ori_reward1 + ori_reward2) * 1 +  wel_reward * 1 + vel_reward + (MotionCommandMagnitude()==0 ? 1f : 0.1f)*u_penalty;

        AddReward(reward);
        float fallang=30f;
        if (Mathf.Abs(EulerTrans(body.eulerAngles[0])) > fallang || Mathf.Abs(EulerTrans(body.eulerAngles[2])) > fallang)
        {
            Vector3 localVelocity = body.InverseTransformDirection(arts[0].velocity);
            Debug.LogError(
                $"[X02newAgent] Episode reset: fall protection; " +
                $"pitch={EulerTrans(body.eulerAngles[0]):F1} deg, " +
                $"roll={EulerTrans(body.eulerAngles[2]):F1} deg, " +
                $"command=({vr:F3}, {vd:F3}, {wr:F3}), " +
                $"localVelocity=({localVelocity.x:F3}, {localVelocity.y:F3}, {localVelocity.z:F3}) m/s.",
                this);
            if (!train)
            {
                X02TargetNavigationController navigator =
                    FindFirstObjectByType<X02TargetNavigationController>();
                if (navigator != null)
                    navigator.HandleAgentEpisodeReset("fall protection");
            }
            EndEpisode();
            return;
        }
        if(train && tt>1000)
        {
            Debug.Log(
                $"[X02newAgent] Episode reset: training time limit; steps={tt}.",
                this);
            EndEpisode();
        }

        // Never inject the training-time random velocity kick during runtime
        // navigation; it bypasses all navigation command limits.
        if(train && pushRobots) HandleRandomPush();
    }

    void UpdateKeyboardStyleCommand(
        bool forwardHeld,
        bool reverseHeld,
        bool leftHeld,
        bool rightHeld,
        bool turnLeftHeld,
        bool turnRightHeld,
        float reverseMagnitude)
    {
        var requested = Vector3.zero;
        if (forwardHeld != reverseHeld)
            requested.x = forwardHeld ? 0.8f : -Mathf.Clamp(reverseMagnitude, 0.4f, 1f);
        else if (leftHeld != rightHeld)
            requested.y = leftHeld ? -0.3f : 0.3f;
        else if (turnLeftHeld != turnRightHeld)
            requested.z = turnLeftHeld ? -0.6f : 0.6f;

        // Switching axes or reversing must wait for physical support, not just
        // a zero request while the policy and body still carry momentum.
        if (requested != Vector3.zero && requested.normalized != _keyboardDirection)
        {
            if (!IsGaitSettled() || !IsGaitSupportPhase())
                requested = Vector3.zero;
            else
                _keyboardDirection = requested.normalized;
        }
        // Release immediately requests a stop. The policy owns the single ramp,
        // and the measured-velocity brake can engage on this same physics step.
        vr = requested.x;
        vd = requested.y;
        wr = requested.z;
    }

    float MotionCommandMagnitude()
    {
        if (train) return Mathf.Max(Mathf.Abs(vr), Mathf.Abs(vd), Mathf.Abs(wr));
        return Mathf.Max(Mathf.Abs(_policyForwardCommand),
            Mathf.Abs(_policyLateralCommand), Mathf.Abs(_policyTurnCommand));
    }

    void UpdatePolicyCommands()
    {
        // A zero request must brake the policy before removing its stepping
        // scaffold. Keep requests separate so a one-shot stop stays latched.
        if (train)
        {
            _policyForwardCommand = vr;
            _policyLateralCommand = vd;
            _policyTurnCommand = wr;
            return;
        }
        bool stoppingForward = Mathf.Abs(vr) <= standCommandDeadband &&
                               Mathf.Abs(_policyForwardCommand) > standCommandDeadband;
        bool stoppingLateral = Mathf.Abs(vd) <= standCommandDeadband &&
                               Mathf.Abs(_policyLateralCommand) > standCommandDeadband;
        bool stoppingTurn = Mathf.Abs(wr) <= standCommandDeadband &&
                            Mathf.Abs(_policyTurnCommand) > standCommandDeadband;
        // A replacement turn must wait for the previous translation command
        // to brake. Explicit combined navigation requests remain supported.
        _policyForwardCommand = ApproachLinearCommand(
            _policyForwardCommand, stoppingLateral || stoppingTurn ? 0f : vr);
        _policyLateralCommand = ApproachLinearCommand(
            _policyLateralCommand, stoppingForward || stoppingTurn ? 0f : vd);
        float requestedTurn = stoppingForward || stoppingLateral ? 0f : wr;
        bool reversingTurn = _policyTurnCommand * requestedTurn < 0f;
        float turnRate = reversingTurn || Mathf.Abs(requestedTurn) < Mathf.Abs(_policyTurnCommand)
            ? 1.8f : 1.2f;
        _policyTurnCommand = Mathf.MoveTowards(_policyTurnCommand,
            reversingTurn ? 0f : requestedTurn, turnRate * Time.fixedDeltaTime);
    }

    float ApproachLinearCommand(float current, float requested)
    {
        bool reversing = current * requested < 0f;
        float rate = reversing || Mathf.Abs(requested) < Mathf.Abs(current)
            ? stopLinearDeceleration : commandLinearAcceleration;
        return Mathf.MoveTowards(current, reversing ? 0f : requested,
            Mathf.Max(0.1f, rate) * Time.fixedDeltaTime);
    }

    void UpdateStoppingBrake()
    {
        if (train || Mathf.Max(Mathf.Abs(vr), Mathf.Abs(vd), Mathf.Abs(wr)) > standCommandDeadband)
        {
            _brakingTranslation = false;
            _stopBrakeStableTime = 0f;
            return;
        }
        _brakingTranslation |= Mathf.Abs(_policyForwardCommand) > standCommandDeadband ||
                               Mathf.Abs(_policyLateralCommand) > standCommandDeadband;
        if (!_brakingTranslation) return;

        // As in terminal navigation braking, remove residual planar momentum
        // with a bounded force. The policy still balances the articulated body;
        // never overwrite its pose, angular velocity or vertical motion.
        Vector3 planarVelocity = Vector3.ProjectOnPlane(arts[0].velocity, Vector3.up);
        Vector3 acceleration = Vector3.ClampMagnitude(
            -planarVelocity / 0.35f, Mathf.Max(0.1f, stopLinearDeceleration));
        // The root link is only a fraction of the connected robot's mass.
        arts[0].AddForce(acceleration * _articulationMass, ForceMode.Force);
        bool stable = IsGaitSettled() && planarVelocity.magnitude <= 0.03f;
        _stopBrakeStableTime = stable ? _stopBrakeStableTime + Time.fixedDeltaTime : 0f;
        if (_stopBrakeStableTime >= 0.25f) _brakingTranslation = false;
    }

    void UpdateGaitAmplitude()
    {
        bool wantsToStand = MotionCommandMagnitude() <= standCommandDeadband;
        if (wantsToStand && !train)
        {
            // Keep the current swing intact until both reference feet have
            // landed. Shrinking it mid-swing can leave forward momentum on
            // an incomplete support step even after a gradual command stop.
            if (IsGaitSupportPhase(0))
            {
                float halfCycleSeconds = Mathf.Max(1, T1) * Time.fixedDeltaTime;
                _gaitAmplitude = Mathf.MoveTowards(_gaitAmplitude, 0f,
                    40f * halfCycleSeconds / Mathf.Max(0.05f, gaitStopBlendSeconds));
            }
            return;
        }
        float targetAmplitude = wantsToStand ? 0f : 40f;
        float blendSeconds = wantsToStand ? gaitStopBlendSeconds : gaitStartBlendSeconds;
        float blendRate = 40f / Mathf.Max(0.05f, blendSeconds);
        _gaitAmplitude = Mathf.MoveTowards(
            _gaitAmplitude,
            targetAmplitude,
            blendRate * Time.fixedDeltaTime);
    }

    void LogRuntimeGaitTelemetry(Vector3 localVelocity, Vector3 localAngularVelocity)
    {
        if (train || Time.time < _nextRuntimeGaitTelemetryTime)
            return;
        if (MotionCommandMagnitude() <= standCommandDeadband &&
            localVelocity.magnitude <= 0.05f)
            return;

        _nextRuntimeGaitTelemetryTime = Time.time + 0.25f;
        float actionSumSquares = 0f;
        float actionMaximum = 0f;
        for (int i = 0; i < ActionNum; i++)
        {
            actionSumSquares += u[i] * u[i];
            actionMaximum = Mathf.Max(actionMaximum, Mathf.Abs(u[i]));
        }
        float actionRms = Mathf.Sqrt(actionSumSquares / Mathf.Max(1, ActionNum));
        Debug.Log(
            $"[X02Gait] source={(externalCommandActive ? "skill" : keyboard ? "keyboard" : _automaticReverseHeld ? "auto-S" : "external")}; " +
            $"command=({_policyForwardCommand:F3}, {_policyLateralCommand:F3}, {_policyTurnCommand:F3}); " +
            $"requested=({vr:F3}, {vd:F3}, {wr:F3}); " +
            $"phase={tp}/{2 * T1}; amplitude={_gaitAmplitude:F1}; " +
            $"localVelocity=({localVelocity.x:F3}, {localVelocity.y:F3}, {localVelocity.z:F3}); " +
            $"localAngularVelocity=({localAngularVelocity.x:F3}, {localAngularVelocity.y:F3}, {localAngularVelocity.z:F3}); " +
            $"tilt=({EulerTrans(body.eulerAngles[0]):F1}, {EulerTrans(body.eulerAngles[2]):F1}); " +
            $"policyActionRms={actionRms:F3}; policyActionMax={actionMaximum:F3}.",
            this);
    }

    void RandomizeFriction()
    {
        if (_colliders == null || _colliders.Length == 0) return;
        var minFriction = Mathf.Min(frictionRange.x, frictionRange.y);
        var maxFriction = Mathf.Max(frictionRange.x, frictionRange.y);
        var frictionValue = Random.Range(minFriction, maxFriction);
        foreach (var col in _colliders)
        {
            if (col == null) continue;
            var mat = new PhysicMaterial
            {
                dynamicFriction = frictionValue,
                staticFriction = frictionValue,
                frictionCombine = PhysicMaterialCombine.Multiply
            };
            col.material = mat;
        }
    }

    void RandomizeBaseMass()
    {
        var minDelta = Mathf.Min(baseMassDeltaRange.x, baseMassDeltaRange.y);
        var maxDelta = Mathf.Max(baseMassDeltaRange.x, baseMassDeltaRange.y);
        var delta = Random.Range(minDelta, maxDelta);
        arts[0].mass = Mathf.Max(0.1f, _baseMass + delta);
    }

    void HandleRandomPush()
    {
        if (pushIntervalSeconds <= 0f || maxPushVelocity <= 0f) return;
        _pushTimer += Time.fixedDeltaTime;
        if (_pushTimer < pushIntervalSeconds) return;
        _pushTimer = 0f;
        var dir2D = Random.insideUnitCircle;
        if (dir2D == Vector2.zero) return;
        dir2D.Normalize();
        var magnitude = Random.Range(1f, maxPushVelocity);
        var pushVelocity = new Vector3(dir2D.x, 0f, dir2D.y) * magnitude;
        arts[0].AddForce(pushVelocity, ForceMode.VelocityChange);
    }

    Vector3 ApplyVectorNoise(Vector3 value, float magnitude)
    {
        if (!addNoise || magnitude <= 0f) return value;
        return new Vector3(
            ApplyNoise(value.x, magnitude),
            ApplyNoise(value.y, magnitude),
            ApplyNoise(value.z, magnitude));
    }

    float ApplyNoise(float value, float magnitude)
    {
        if (!addNoise || magnitude <= 0f) return value;
        return value + Random.Range(-magnitude, magnitude);
    }

}
