using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>One retargeted HOLD source/hybrid key. World-space positions and thigh-direction bend vectors; radians.</summary>
    public struct UHPAMantleReferencePose
    {
        public float Time, Pitch, PelvisPitch;
        /// <summary>Additional shoulder-reach rotation about the spine pivot; never rotates the pelvis.</summary>
        public float TorsoHinge;
        public float3 Hips, RightSole, LeftSole;
    }

    /// <summary>Thirty-two inline keys without FixedList4096's unused padding. Blittable and Burst compatible.</summary>
    public struct UHPAMantleReferencePoses
    {
        public int Length;
        private UHPAMantleReferencePose k0, k1, k2, k3, k4, k5, k6, k7, k8, k9, k10, k11, k12, k13, k14, k15, k16, k17, k18, k19, k20, k21, k22, k23, k24, k25, k26, k27, k28, k29, k30, k31;
        public UHPAMantleReferencePose this[int index]
        {
            readonly get
            {
                switch (index)
                {
                    case 0: return k0;
                    case 1: return k1;
                    case 2: return k2;
                    case 3: return k3;
                    case 4: return k4;
                    case 5: return k5;
                    case 6: return k6;
                    case 7: return k7;
                    case 8: return k8;
                    case 9: return k9;
                    case 10: return k10;
                    case 11: return k11;
                    case 12: return k12;
                    case 13: return k13;
                    case 14: return k14;
                    case 15: return k15;
                    case 16: return k16;
                    case 17: return k17;
                    case 18: return k18;
                    case 19: return k19;
                    case 20: return k20;
                    case 21: return k21;
                    case 22: return k22;
                    case 23: return k23;
                    case 24: return k24;
                    case 25: return k25;
                    case 26: return k26;
                    case 27: return k27;
                    case 28: return k28;
                    case 29: return k29;
                    case 30: return k30;
                    case 31: return k31;
                    default: return default;
                }
            }
            set
            {
                switch (index)
                {
                    case 0: k0 = value; break;
                    case 1: k1 = value; break;
                    case 2: k2 = value; break;
                    case 3: k3 = value; break;
                    case 4: k4 = value; break;
                    case 5: k5 = value; break;
                    case 6: k6 = value; break;
                    case 7: k7 = value; break;
                    case 8: k8 = value; break;
                    case 9: k9 = value; break;
                    case 10: k10 = value; break;
                    case 11: k11 = value; break;
                    case 12: k12 = value; break;
                    case 13: k13 = value; break;
                    case 14: k14 = value; break;
                    case 15: k15 = value; break;
                    case 16: k16 = value; break;
                    case 17: k17 = value; break;
                    case 18: k18 = value; break;
                    case 19: k19 = value; break;
                    case 20: k20 = value; break;
                    case 21: k21 = value; break;
                    case 22: k22 = value; break;
                    case 23: k23 = value; break;
                    case 24: k24 = value; break;
                    case 25: k25 = value; break;
                    case 26: k26 = value; break;
                    case 27: k27 = value; break;
                    case 28: k28 = value; break;
                    case 29: k29 = value; break;
                    case 30: k30 = value; break;
                    case 31: k31 = value; break;
                }
            }
        }
        public void Add(UHPAMantleReferencePose key) { this[Length] = key; Length++; }
    }

    /// <summary>
    /// RAI Institute and Boston Dynamics, HOLD (2026), I1, I7 and I15, CC BY 4.0.
    /// https://github.com/rai-opensource/hold, revision f80b04d384d4ec8922c88deada878c88597a3cf9.
    /// Derived from I1 frames740..1020, I7 frames500..960 and I15 frames676..1140; each maps its leading foot to targetRight. Coordinates are right/up/depth,
    /// in performer leg lengths. See docs/uhpa/specs/climb.md for measurements and retarget hypotheses.
    /// This is a pose clip, not a posture/clearance search: each plan transforms the same measured keys.
    /// </summary>
    public static class MantleReference
    {
        public const float SourceLegLength = .89921f;
        public const float SourceHeightOverLeg = 1.042471674f;
        public const float SourceDuration = 3.50364f;
        public const float HighHeightOverLeg = 1.472836939f;
        public const float HighDuration = 3.870688f;
        private const float HighHandPlant = 119f / 464f;
        // Visual/FK contact brackets: I7 575..585 and I15 770..780; nominal midpoints.
        public const float FirstHandContact = 40f / 420f;
        private const float HighFirstHandContact = 99f / 464f;
        private const float HighHandApex = 104f / 464f;
        private const float HighLeadOff = 132f / 464f, HighTrailOff = 130f / 464f;
        private const float HighLeadOn = 209f / 464f, HighTrailOn = 299f / 464f;
        // I15 recovers the leading hand inboard before its sole touches; the opposite palm remains.
        // Retarget mobility proxies selected before measured wrist lift; these are not force-release
        // measurements. Raw captured poses and subsequent recovery landmarks remain unchanged.
        private const float HighRightRelease = 159f / 464f, HighLeftRelease = 224f / 464f;
        private const float HighRecenterOff = 314f / 464f, HighRecenterOn = 404f / 464f;
        public const int KeyCount = 10;
        public const float LowSourceStart = -40f / 420f;
        public const float HandPlant = 60f / 420f;
        public const float LeadOff = 30f / 420f;
        public const float LeadOn = 105f / 420f;
        public const float TrailOff = 75f / 420f;
        public const float TrailOn = 285f / 420f;
        public const float RightRelease = 120f / 420f;
        public const float LeftRelease = 140f / 420f;
        public const float LeadRecenterOff = 315f / 420f;
        public const float LeadRecenterOn = 375f / 420f;
        // Hypothesis: enough air above the estimated prop top to flatten the source edge/toe contact.
        public const float FlatSoleClearance = .05f;
        // Hypothesis: contact-envelope numerical margin, in target leg lengths.
        public const float ContactMargin = .005f;

        private struct SourceKey
        {
            public float T, Pitch, Pelvis;
            public quaternion PelvisRotation, SpineRotation, ChestRotation;
            public quaternion RightFootRotation, LeftFootRotation, RightClavicleMotion, LeftClavicleMotion;
            public float3 RightAnkle, LeftAnkle;
            public float3 Hips, RightSole, LeftSole, RightKnee, LeftKnee, RightPalm, LeftPalm, RightReach, LeftReach, RightElbow, LeftElbow, RightArmReach, LeftArmReach;
        }
        // HOLD I7 measured walking prefix f500..540, five-frame arm sampling. Source T keeps
        // the original f540..960 basis so every climb/contact landmark remains unchanged.
        // HOLD I1 lower crate (.623590517L), sourceRight→targetRight via M=(-Y,Z,X).
        // This is an explicit hybrid: I1 lower-body geometry with I7 loaded upper-body channels.
        // Its recorded unloaded hands are never copied into the upper track. Canonical source phases
        // align measured semantic events; they are a retiming hypothesis, not a recorded hands-first I1.
        public const float LowerHeightOverLeg=.623590517f;
        private const int LowerKeyCount=20;
        private static SourceKey LowerKey(int i)
        {
            switch(i)
            {
                case 0: return new SourceKey { T = -40f/420f, Hips = new float3(-0.015925090f, 1.078140822f, -1.449270549f), RightAnkle = new float3(0.037055758f, 0.118740354f, -1.281181702f), LeftAnkle = new float3(-0.125142541f, 0.201370067f, -1.736734534f), RightSole = new float3(0.053907604f, 0.008988428f, -1.206606117f), LeftSole = new float3(-0.113964291f, 0.064998735f, -1.722547961f), RightKnee = new float3(-0.013197804f, -0.481109675f, 0.184993314f), LeftKnee = new float3(-0.034872149f, -0.512980574f, 0.038705188f), RightReach = new float3(-0.041663646f, -0.964303004f, 0.166592272f), LeftReach = new float3(-0.014572958f, -0.871868219f, -0.285967411f), RightPalm = new float3(0.306026178f, 0.993740832f, -1.389762313f), LeftPalm = new float3(-0.383277952f, 0.997606229f, -1.314047168f), RightElbow = new float3(0.139804353f, -0.281223614f, -0.124909024f), LeftElbow = new float3(-0.157158095f, -0.289162941f, -0.076943935f), RightArmReach = new float3(0.181841225f, -0.547988422f, 0.003754845f), LeftArmReach = new float3(-0.184741912f, -0.552162702f, 0.062896015f), PelvisRotation = new quaternion(0.034915661f, -0.020600671f, 0.014711905f, 0.999069602f), SpineRotation = new quaternion(0.061443606f, 0.000331949f, -0.001104407f, 0.998109890f), ChestRotation = new quaternion(0.100554180f, 0.008716797f, -0.001624412f, 0.994892072f), RightFootRotation = new quaternion(-0.012262929f, -0.050053787f, -0.004616382f, 0.998660567f), LeftFootRotation = new quaternion(0.287593738f, 0.012224404f, 0.071743851f, 0.954983364f), RightClavicleMotion = new quaternion(0.060071498f, -0.038872163f, -0.217510116f, 0.973431929f), LeftClavicleMotion = new quaternion(0.044928884f, 0.072786312f, 0.156445047f, 0.983975861f), Pitch = math.radians(5.639760182f), Pelvis = math.radians(-3.942287898f) };
                case 1: return new SourceKey { T = -35f/420f, Hips = new float3(-0.008574193f, 1.079764469f, -1.406010354f), RightAnkle = new float3(0.037198166f, 0.117714884f, -1.280815734f), LeftAnkle = new float3(-0.133495367f, 0.253240068f, -1.666263270f), RightSole = new float3(0.053863652f, 0.007938282f, -1.206513323f), LeftSole = new float3(-0.120588395f, 0.121295623f, -1.697413876f), RightKnee = new float3(-0.016644631f, -0.487262386f, 0.167814035f), LeftKnee = new float3(-0.048774089f, -0.502252081f, 0.105958308f), RightReach = new float3(-0.048778416f, -0.968598567f, 0.124137993f), LeftReach = new float3(-0.030370399f, -0.819975419f, -0.259196290f), RightPalm = new float3(0.311832621f, 0.991149104f, -1.350208143f), LeftPalm = new float3(-0.378756922f, 0.994884349f, -1.298305935f), RightElbow = new float3(0.139276037f, -0.282483653f, -0.122635287f), LeftElbow = new float3(-0.154585308f, -0.289103301f, -0.082200402f), RightArmReach = new float3(0.179885741f, -0.550589833f, 0.003677344f), LeftArmReach = new float3(-0.187691725f, -0.558637936f, 0.043258748f), PelvisRotation = new quaternion(0.027995666f, -0.018302063f, 0.023389302f, 0.999166762f), SpineRotation = new quaternion(0.056814032f, -0.002636208f, -0.005172618f, 0.998367898f), ChestRotation = new quaternion(0.096718125f, 0.004466309f, -0.007090590f, 0.995276534f), RightFootRotation = new quaternion(-0.012410757f, -0.049295056f, -0.005670033f, 0.998691054f), LeftFootRotation = new quaternion(0.432099105f, 0.001234243f, 0.078626176f, 0.898391209f), RightClavicleMotion = new quaternion(0.060128568f, -0.039211576f, -0.217487507f, 0.973419844f), LeftClavicleMotion = new quaternion(0.044788371f, 0.068155354f, 0.157942640f, 0.984074678f), Pitch = math.radians(5.072050996f), Pelvis = math.radians(-4.750904807f) };
                case 2: return new SourceKey { T = -30f/420f, Hips = new float3(-0.003469712f, 1.083289786f, -1.363406290f), RightAnkle = new float3(0.037070205f, 0.117135436f, -1.280617439f), LeftAnkle = new float3(-0.137543073f, 0.293097319f, -1.584809250f), RightSole = new float3(0.054113165f, 0.007406113f, -1.206543964f), LeftSole = new float3(-0.129691590f, 0.174083206f, -1.640955036f), RightKnee = new float3(-0.017549460f, -0.494284558f, 0.145732699f), LeftKnee = new float3(-0.056300258f, -0.486565964f, 0.161080944f), RightReach = new float3(-0.053981833f, -0.973188669f, 0.082897753f), LeftReach = new float3(-0.039551610f, -0.783158149f, -0.221511861f), RightPalm = new float3(0.317290268f, 0.990265576f, -1.308831175f), LeftPalm = new float3(-0.374580589f, 0.994529763f, -1.283344375f), RightElbow = new float3(0.140813686f, -0.283776819f, -0.117798410f), LeftElbow = new float3(-0.151492441f, -0.289258242f, -0.087257963f), RightArmReach = new float3(0.179710180f, -0.553107821f, 0.006430519f), LeftArmReach = new float3(-0.189398823f, -0.563996572f, 0.024844262f), PelvisRotation = new quaternion(0.018013003f, -0.012563258f, 0.025935258f, 0.999422362f), SpineRotation = new quaternion(0.051270334f, -0.005273490f, -0.008460753f, 0.998635048f), ChestRotation = new quaternion(0.093276987f, -0.000774257f, -0.010672639f, 0.995582693f), RightFootRotation = new quaternion(-0.012232088f, -0.049137047f, -0.003858972f, 0.998709685f), LeftFootRotation = new quaternion(0.499474312f, 0.013247018f, 0.056834157f, 0.864360924f), RightClavicleMotion = new quaternion(0.061068976f, -0.041737466f, -0.218928726f, 0.972933079f), LeftClavicleMotion = new quaternion(0.044530956f, 0.064203366f, 0.158825950f, 0.984209957f), Pitch = math.radians(4.399073965f), Pelvis = math.radians(-5.873262631f) };
                case 3: return new SourceKey { T = -25f/420f, Hips = new float3(0.000011121f, 1.088727893f, -1.321636292f), RightAnkle = new float3(0.037099839f, 0.117586689f, -1.280242042f), LeftAnkle = new float3(-0.136072088f, 0.312457244f, -1.504588421f), RightSole = new float3(0.054456637f, 0.007566128f, -1.206861002f), LeftSole = new float3(-0.137155741f, 0.188677157f, -1.550063230f), RightKnee = new float3(-0.018213588f, -0.501176892f, 0.119804904f), LeftKnee = new float3(-0.055273376f, -0.472825751f, 0.198100707f), RightReach = new float3(-0.057448030f, -0.977802455f, 0.042906095f), LeftReach = new float3(-0.041546460f, -0.769609397f, -0.184463974f), RightPalm = new float3(0.321965832f, 0.992785658f, -1.265872396f), LeftPalm = new float3(-0.370422232f, 0.997611193f, -1.267578404f), RightElbow = new float3(0.142914092f, -0.285023529f, -0.112122221f), LeftElbow = new float3(-0.148399337f, -0.289243832f, -0.092465585f), RightArmReach = new float3(0.180223928f, -0.554923688f, 0.011355846f), LeftArmReach = new float3(-0.189347397f, -0.567814764f, 0.008561369f), PelvisRotation = new quaternion(0.009084963f, -0.005602718f, 0.024031669f, 0.999654216f), SpineRotation = new quaternion(0.044792727f, -0.007686897f, -0.010590060f, 0.998910593f), ChestRotation = new quaternion(0.090014371f, -0.006303621f, -0.012551567f, 0.995841421f), RightFootRotation = new quaternion(-0.009834324f, -0.048962032f, -0.002481476f, 0.998749142f), LeftFootRotation = new quaternion(0.462259100f, 0.037653580f, 0.019224450f, 0.885736503f), RightClavicleMotion = new quaternion(0.061908373f, -0.045323803f, -0.219399349f, 0.972613506f), LeftClavicleMotion = new quaternion(0.043722516f, 0.059772001f, 0.158176757f, 0.984629759f), Pitch = math.radians(3.696678031f), Pelvis = math.radians(-6.856231359f) };
                case 4: return new SourceKey { T = -20f/420f, Hips = new float3(0.001868307f, 1.095333691f, -1.280878293f), RightAnkle = new float3(0.037361178f, 0.118494227f, -1.279818005f), LeftAnkle = new float3(-0.131493043f, 0.304853792f, -1.409433875f), RightSole = new float3(0.054492702f, 0.007978055f, -1.207209162f), LeftSole = new float3(-0.132218916f, 0.175294894f, -1.435091609f), RightKnee = new float3(-0.019276844f, -0.507544140f, 0.088828916f), LeftKnee = new float3(-0.051665773f, -0.459636710f, 0.227877094f), RightReach = new float3(-0.059075476f, -0.982699908f, 0.003577752f), LeftReach = new float3(-0.038793003f, -0.784619455f, -0.131073046f), RightPalm = new float3(0.325731136f, 0.998315004f, -1.222121437f), LeftPalm = new float3(-0.366623619f, 1.004452703f, -1.249499023f), RightElbow = new float3(0.143086202f, -0.287006017f, -0.106715169f), LeftElbow = new float3(-0.145827401f, -0.288064613f, -0.099936930f), RightArmReach = new float3(0.180171531f, -0.556676348f, 0.017331371f), LeftArmReach = new float3(-0.188298941f, -0.568649646f, -0.005315788f), PelvisRotation = new quaternion(0.003356061f, -0.000569746f, 0.019909600f, 0.999795989f), SpineRotation = new quaternion(0.039558542f, -0.009920625f, -0.012304836f, 0.999092235f), ChestRotation = new quaternion(0.086791267f, -0.011087900f, -0.013293519f, 0.996076110f), RightFootRotation = new quaternion(-0.006617462f, -0.049413610f, -0.003280816f, 0.998751090f), LeftFootRotation = new quaternion(0.392295186f, 0.024920070f, 0.020626102f, 0.919270385f), RightClavicleMotion = new quaternion(0.061169691f, -0.045740406f, -0.216863637f, 0.973209251f), LeftClavicleMotion = new quaternion(0.042829852f, 0.053032837f, 0.158286157f, 0.985037367f), Pitch = math.radians(3.144200262f), Pelvis = math.radians(-7.481499636f) };
                case 5: return new SourceKey { T = -15f/420f, Hips = new float3(0.002457713f, 1.100338084f, -1.242566887f), RightAnkle = new float3(0.037636335f, 0.119190022f, -1.279557354f), LeftAnkle = new float3(-0.125291586f, 0.273034002f, -1.301205884f), RightSole = new float3(0.054527273f, 0.008230551f, -1.207245340f), LeftSole = new float3(-0.127438019f, 0.140507315f, -1.301326037f), RightKnee = new float3(-0.020223364f, -0.512074676f, 0.056866240f), LeftKnee = new float3(-0.046198128f, -0.449778270f, 0.247847671f), RightReach = new float3(-0.059423125f, -0.986226584f, -0.034062537f), LeftReach = new float3(-0.033147552f, -0.822225560f, -0.061566928f), RightPalm = new float3(0.328436152f, 1.004553315f, -1.177722265f), LeftPalm = new float3(-0.363794209f, 1.010555476f, -1.229266823f), RightElbow = new float3(0.143953097f, -0.287720344f, -0.103579687f), LeftElbow = new float3(-0.143758176f, -0.286363277f, -0.107535589f), RightArmReach = new float3(0.180499682f, -0.555933807f, 0.023742104f), LeftArmReach = new float3(-0.187117350f, -0.568527998f, -0.018159948f), PelvisRotation = new quaternion(0.000520533f, 0.001477096f, 0.015854396f, 0.999873085f), SpineRotation = new quaternion(0.037726469f, -0.012690854f, -0.014012430f, 0.999109257f), ChestRotation = new quaternion(0.084589341f, -0.015662966f, -0.013273054f, 0.996204367f), RightFootRotation = new quaternion(-0.003969628f, -0.049528836f, -0.004731368f, 0.998753599f), LeftFootRotation = new quaternion(0.303607325f, 0.019228335f, 0.015030358f, 0.952484620f), RightClavicleMotion = new quaternion(0.060847057f, -0.045878705f, -0.215780748f, 0.973463635f), LeftClavicleMotion = new quaternion(0.041899954f, 0.047665667f, 0.157650605f, 0.985453533f), Pitch = math.radians(2.901293802f), Pelvis = math.radians(-7.793112725f) };
                case 6: return new SourceKey { T = -10f/420f, Hips = new float3(0.002557801f, 1.101594742f, -1.207380445f), RightAnkle = new float3(0.037751097f, 0.119584731f, -1.279363152f), LeftAnkle = new float3(-0.119660213f, 0.229771059f, -1.176674008f), RightSole = new float3(0.054526588f, 0.008306554f, -1.207525642f), LeftSole = new float3(-0.121877943f, 0.099737426f, -1.149013701f), RightKnee = new float3(-0.021659044f, -0.514237295f, 0.030888798f), LeftKnee = new float3(-0.041463363f, -0.442792594f, 0.260919021f), RightReach = new float3(-0.059428810f, -0.986689298f, -0.069047405f), LeftReach = new float3(-0.027595907f, -0.867144396f, 0.027771135f), RightPalm = new float3(0.330419500f, 1.008619793f, -1.132065673f), LeftPalm = new float3(-0.361691390f, 1.012207250f, -1.205065171f), RightElbow = new float3(0.146272665f, -0.287417284f, -0.101142742f), LeftElbow = new float3(-0.142065717f, -0.284533581f, -0.114421219f), RightArmReach = new float3(0.181472021f, -0.553843629f, 0.030245845f), LeftArmReach = new float3(-0.186057262f, -0.567739103f, -0.028722155f), PelvisRotation = new quaternion(0.004837098f, 0.001668747f, 0.013617356f, 0.999894187f), SpineRotation = new quaternion(0.040160086f, -0.016492564f, -0.015087127f, 0.998943212f), ChestRotation = new quaternion(0.084214100f, -0.020966678f, -0.012506629f, 0.996148567f), RightFootRotation = new quaternion(-0.001915120f, -0.049459839f, -0.005380207f, 0.998759786f), LeftFootRotation = new quaternion(0.203972708f, 0.013043021f, 0.016171297f, 0.978756100f), RightClavicleMotion = new quaternion(0.060488029f, -0.044633681f, -0.215392025f, 0.973629965f), LeftClavicleMotion = new quaternion(0.042234419f, 0.044731987f, 0.160184516f, 0.985168120f), Pitch = math.radians(3.139422855f), Pelvis = math.radians(-7.295758684f) };
                case 7: return new SourceKey { T = -5f/420f, Hips = new float3(0.001801581f, 1.099359447f, -1.172305213f), RightAnkle = new float3(0.037640600f, 0.119570358f, -1.279489417f), LeftAnkle = new float3(-0.115837616f, 0.186551022f, -1.044772947f), RightSole = new float3(0.054516848f, 0.008154560f, -1.207859808f), LeftSole = new float3(-0.116204311f, 0.066789917f, -0.989417066f), RightKnee = new float3(-0.022235634f, -0.515053832f, 0.009399653f), LeftKnee = new float3(-0.035603401f, -0.443413116f, 0.260730576f), RightReach = new float3(-0.058786050f, -0.984468893f, -0.104346836f), LeftReach = new float3(-0.023014129f, -0.908128621f, 0.124694896f), RightPalm = new float3(0.332031356f, 1.009103702f, -1.085182254f), LeftPalm = new float3(-0.361299788f, 1.009104380f, -1.177295717f), RightElbow = new float3(0.149485329f, -0.286644774f, -0.098606047f), LeftElbow = new float3(-0.140043296f, -0.283381064f, -0.119654877f), RightArmReach = new float3(0.183253824f, -0.551522646f, 0.036243329f), LeftArmReach = new float3(-0.185737565f, -0.567257563f, -0.037125366f), PelvisRotation = new quaternion(0.007796748f, 0.001257120f, 0.013536341f, 0.999877191f), SpineRotation = new quaternion(0.044787294f, -0.019296323f, -0.016001120f, 0.998681989f), ChestRotation = new quaternion(0.087461520f, -0.024651226f, -0.012851911f, 0.995779909f), RightFootRotation = new quaternion(-0.000865487f, -0.049322873f, -0.005092758f, 0.998769527f), LeftFootRotation = new quaternion(0.087309993f, 0.005826733f, 0.027347160f, 0.995788706f), RightClavicleMotion = new quaternion(0.059824503f, -0.045994677f, -0.212536964f, 0.974234857f), LeftClavicleMotion = new quaternion(0.043081711f, 0.041339682f, 0.164764674f, 0.984524047f), Pitch = math.radians(3.593150956f), Pelvis = math.radians(-6.958169976f) };
                case 8: return new SourceKey { T = 0f, Hips = new float3(0.000000000f, 1.094232725f, -1.137830507f), RightAnkle = new float3(0.037339856f, 0.119390846f, -1.280461397f), LeftAnkle = new float3(-0.114157525f, 0.156659019f, -0.909598020f), RightSole = new float3(0.054310042f, 0.007990854f, -1.209005505f), LeftSole = new float3(-0.112602596f, 0.049704579f, -0.832721712f), RightKnee = new float3(-0.021521947f, -0.515122118f, -0.007016849f), LeftKnee = new float3(-0.029183413f, -0.449347452f, 0.251193994f), RightReach = new float3(-0.057300870f, -0.979448474f, -0.140229460f), LeftReach = new float3(-0.019516799f, -0.932967110f, 0.225831057f), RightPalm = new float3(0.332795791f, 1.006133959f, -1.038089936f), LeftPalm = new float3(-0.361986359f, 1.002556591f, -1.145468655f), RightElbow = new float3(0.153500971f, -0.285240659f, -0.096485545f), LeftElbow = new float3(-0.137541390f, -0.283102964f, -0.123163795f), RightArmReach = new float3(0.186718748f, -0.548925817f, 0.040815838f), LeftArmReach = new float3(-0.184664486f, -0.567481902f, -0.043207644f), PelvisRotation = new quaternion(0.015033700f, -0.000792436f, 0.012972490f, 0.999802518f), SpineRotation = new quaternion(0.050675179f, -0.022976869f, -0.015874439f, 0.998324643f), ChestRotation = new quaternion(0.092114244f, -0.028996479f, -0.012059288f, 0.995253105f), RightFootRotation = new quaternion(-0.000869609f, -0.048851579f, -0.004803044f, 0.998794122f), LeftFootRotation = new quaternion(-0.008945763f, 0.005309567f, 0.037659691f, 0.999236473f), RightClavicleMotion = new quaternion(0.060417411f, -0.049118078f, -0.212595657f, 0.974032975f), LeftClavicleMotion = new quaternion(0.043650999f, 0.039626947f, 0.167604727f, 0.984089910f), Pitch = math.radians(4.255809982f), Pelvis = math.radians(-6.136912426f) };
                case 9: return new SourceKey { T = 30f/420f, Hips = new float3(-0.027902270f, 1.056077010f, -0.904225454f), RightAnkle = new float3(0.055372123f, 0.201131980f, -1.207453928f), LeftAnkle = new float3(-0.093842751f, 0.114810645f, -0.626759971f), RightSole = new float3(0.056976555f, 0.062228107f, -1.194788091f), LeftSole = new float3(-0.098298948f, 0.014292411f, -0.541102546f), RightKnee = new float3(0.020036635f, -0.513737400f, 0.039187296f), LeftKnee = new float3(0.004644317f, -0.458959254f, 0.234942675f), RightReach = new float3(-0.011507142f, -0.855311201f, -0.302802506f), LeftReach = new float3(0.028841053f, -0.940900195f, 0.277039514f), RightPalm = new float3(0.325545279f, 0.998234147f, -0.800771698f), LeftPalm = new float3(-0.385062122f, 0.944664461f, -0.910857407f), RightElbow = new float3(0.179759275f, -0.266486310f, -0.104431278f), LeftElbow = new float3(-0.118449649f, -0.290536606f, -0.125667831f), RightArmReach = new float3(0.227401363f, -0.527791164f, 0.033173075f), LeftArmReach = new float3(-0.160704947f, -0.575627048f, -0.045524942f), PelvisRotation = new quaternion(0.036960671f, -0.011261227f, -0.009603119f, 0.999207123f), SpineRotation = new quaternion(0.058934144f, -0.035089085f, 0.016478449f, 0.997508889f), ChestRotation = new quaternion(0.091424732f, -0.043462826f, 0.026210369f, 0.994517731f), RightFootRotation = new quaternion(0.269255271f, -0.027532834f, -0.096056020f, 0.957870964f), LeftFootRotation = new quaternion(-0.047262910f, 0.011521780f, 0.005281086f, 0.998802071f), RightClavicleMotion = new quaternion(0.061921004f, -0.040762876f, -0.222196756f, 0.972179396f), LeftClavicleMotion = new quaternion(0.043106190f, 0.038128307f, 0.166493444f, 0.984361733f), Pitch = math.radians(5.114508727f), Pelvis = math.radians(-3.630065489f) };
                case 10: return new SourceKey { T = (30f+75f*16f/82f)/420f, Hips = new float3(-0.046173864f, 1.062515996f, -0.780672557f), RightAnkle = new float3(0.077338165f, 0.423107282f, -0.869151192f), LeftAnkle = new float3(-0.090765809f, 0.112246325f, -0.618313951f), RightSole = new float3(0.074726020f, 0.293242205f, -0.904818291f), LeftSole = new float3(-0.099428015f, 0.006326218f, -0.540340444f), RightKnee = new float3(0.084252630f, -0.392961218f, 0.323026629f), LeftKnee = new float3(0.017184848f, -0.467295211f, 0.217262731f), RightReach = new float3(0.028771313f, -0.642245055f, -0.088560649f), LeftReach = new float3(0.050148771f, -0.947433328f, 0.162440621f), RightPalm = new float3(0.321850586f, 1.018811744f, -0.708805639f), LeftPalm = new float3(-0.413235947f, 0.942856105f, -0.743346505f), RightElbow = new float3(0.179650825f, -0.261543540f, -0.116425082f), LeftElbow = new float3(-0.126325590f, -0.296711256f, -0.101185562f), RightArmReach = new float3(0.248264018f, -0.516182623f, 0.024770244f), LeftArmReach = new float3(-0.163159616f, -0.578139917f, -0.006707434f), PelvisRotation = new quaternion(0.004909399f, -0.014301087f, 0.003958703f, 0.999877845f), SpineRotation = new quaternion(0.054001503f, -0.009854372f, 0.028020128f, 0.998098994f), ChestRotation = new quaternion(0.087847065f, -0.008785932f, 0.033962397f, 0.995516075f), RightFootRotation = new quaternion(0.402053735f, 0.015117165f, -0.108826883f, 0.908999986f), LeftFootRotation = new quaternion(-0.012575506f, 0.013301461f, -0.015550595f, 0.999711512f), RightClavicleMotion = new quaternion(0.060284510f, -0.032622136f, -0.222074095f, 0.972617433f), LeftClavicleMotion = new quaternion(0.044507799f, 0.049446219f, 0.165563058f, 0.983952743f), Pitch = math.radians(4.112699374f), Pelvis = math.radians(-7.333234768f) };
                case 11: return new SourceKey { T = (30f+75f*42f/82f)/420f, Hips = new float3(-0.040190834f, 1.107766827f, -0.616083640f), RightAnkle = new float3(0.053052850f, 0.740908873f, -0.267457263f), LeftAnkle = new float3(-0.091963341f, 0.114432685f, -0.618064371f), RightSole = new float3(0.068646332f, 0.644520876f, -0.176034075f), LeftSole = new float3(-0.099546884f, 0.007187220f, -0.542061749f), RightKnee = new float3(0.077458838f, 0.065345477f, 0.505562384f), LeftKnee = new float3(-0.000240427f, -0.504589777f, 0.106076985f), RightReach = new float3(0.000279431f, -0.383457355f, 0.340504660f), LeftReach = new float3(0.041191746f, -0.976734741f, 0.006140987f), RightPalm = new float3(0.298761152f, 1.040384571f, -0.615702766f), LeftPalm = new float3(-0.448511101f, 1.012828157f, -0.479296921f), RightElbow = new float3(0.165545127f, -0.258726349f, -0.141030952f), LeftElbow = new float3(-0.155843242f, -0.291274953f, -0.071456477f), RightArmReach = new float3(0.240615425f, -0.523324991f, -0.023400333f), LeftArmReach = new float3(-0.186499824f, -0.542035414f, 0.088744390f), PelvisRotation = new quaternion(-0.078153953f, -0.064721074f, 0.074500175f, 0.992044790f), SpineRotation = new quaternion(0.063272452f, -0.009654581f, 0.042622814f, 0.997038957f), ChestRotation = new quaternion(0.112242103f, 0.010792124f, 0.027829693f, 0.993232475f), RightFootRotation = new quaternion(-0.097205195f, -0.033139919f, -0.019847563f, 0.994514439f), LeftFootRotation = new quaternion(-0.004527977f, 0.014308004f, -0.011118097f, 0.999825568f), RightClavicleMotion = new quaternion(0.061775945f, -0.026615164f, -0.230883220f, 0.970653545f), LeftClavicleMotion = new quaternion(0.046295483f, 0.081219377f, 0.157202889f, 0.983131422f), Pitch = math.radians(3.516394466f), Pelvis = math.radians(-17.630920930f) };
                case 12: return new SourceKey { T = (30f+75f*47f/82f)/420f, Hips = new float3(-0.038767362f, 1.110435836f, -0.585390031f), RightAnkle = new float3(0.051088400f, 0.765213361f, -0.166189294f), LeftAnkle = new float3(-0.091819680f, 0.114729571f, -0.617828966f), RightSole = new float3(0.059423126f, 0.682789906f, -0.060997566f), LeftSole = new float3(-0.099403594f, 0.007245233f, -0.542266331f), RightKnee = new float3(0.069288022f, 0.107104117f, 0.499590938f), LeftKnee = new float3(-0.001244545f, -0.507946793f, 0.088610010f), RightReach = new float3(-0.002690118f, -0.363407183f, 0.409796955f), LeftReach = new float3(0.039493563f, -0.977521558f, -0.023035152f), RightPalm = new float3(0.294282214f, 1.036374418f, -0.595753058f), LeftPalm = new float3(-0.450961267f, 1.020762411f, -0.438579633f), RightElbow = new float3(0.164735302f, -0.257409697f, -0.144349473f), LeftElbow = new float3(-0.158700308f, -0.290146714f, -0.069737641f), RightArmReach = new float3(0.237635000f, -0.526388877f, -0.035626026f), LeftArmReach = new float3(-0.188049470f, -0.534460398f, 0.100363516f), PelvisRotation = new quaternion(-0.089394283f, -0.073396960f, 0.081940058f, 0.989902710f), SpineRotation = new quaternion(0.066312339f, -0.017709876f, 0.043952334f, 0.996673079f), ChestRotation = new quaternion(0.118477279f, 0.003292415f, 0.027813971f, 0.992561674f), RightFootRotation = new quaternion(-0.170415558f, -0.047460586f, -0.042623043f, 0.983305297f), LeftFootRotation = new quaternion(-0.002985055f, 0.013841378f, -0.010787530f, 0.999841555f), RightClavicleMotion = new quaternion(0.062769299f, -0.028474798f, -0.232861193f, 0.970064362f), LeftClavicleMotion = new quaternion(0.046401774f, 0.086658555f, 0.155395333f, 0.982949368f), Pitch = math.radians(3.579201346f), Pelvis = math.radians(-19.094143908f) };
                case 13: return new SourceKey { T = (30f+75f*57f/82f)/420f, Hips = new float3(-0.035520068f, 1.102306478f, -0.525893362f), RightAnkle = new float3(0.047696944f, 0.784613574f, -0.033752855f), LeftAnkle = new float3(-0.091330994f, 0.116975026f, -0.617204673f), RightSole = new float3(0.043638372f, 0.710776080f, 0.077822936f), LeftSole = new float3(-0.099091437f, 0.008307052f, -0.543527565f), RightKnee = new float3(0.051434387f, 0.142703912f, 0.492801506f), LeftKnee = new float3(-0.005603439f, -0.509533352f, 0.078788271f), RightReach = new float3(-0.008718635f, -0.337777729f, 0.480813930f), LeftReach = new float3(0.036124720f, -0.965246628f, -0.079984734f), RightPalm = new float3(0.287159939f, 1.020268358f, -0.545795404f), LeftPalm = new float3(-0.451197585f, 1.020335801f, -0.371204195f), RightElbow = new float3(0.165071717f, -0.255969546f, -0.146509938f), LeftElbow = new float3(-0.160694509f, -0.288823700f, -0.070656828f), RightArmReach = new float3(0.231039337f, -0.531523142f, -0.050575367f), LeftArmReach = new float3(-0.186697978f, -0.525008428f, 0.111072494f), PelvisRotation = new quaternion(-0.097346435f, -0.085501280f, 0.090753743f, 0.987409217f), SpineRotation = new quaternion(0.071402281f, -0.029005463f, 0.046286224f, 0.995950793f), ChestRotation = new quaternion(0.127182124f, -0.007224067f, 0.028964263f, 0.991430074f), RightFootRotation = new quaternion(-0.210179565f, -0.073160047f, -0.081614865f, 0.971499445f), LeftFootRotation = new quaternion(0.004893336f, 0.011623415f, -0.009956932f, 0.999870897f), RightClavicleMotion = new quaternion(0.063237140f, -0.032646049f, -0.231560265f, 0.970213968f), LeftClavicleMotion = new quaternion(0.044971559f, 0.084962868f, 0.151786657f, 0.983727442f), Pitch = math.radians(3.883341862f), Pelvis = math.radians(-20.243868110f) };
                case 14: return new SourceKey { T = 105f/420f, Hips = new float3(-0.026434315f, 1.025717028f, -0.375861668f), RightAnkle = new float3(0.015899423f, 0.720167123f, 0.047726228f), LeftAnkle = new float3(-0.096145735f, 0.137765487f, -0.605186761f), RightSole = new float3(0.017625893f, 0.615938425f, 0.132346781f), LeftSole = new float3(-0.097452398f, 0.019754183f, -0.544276571f), RightKnee = new float3(0.032560367f, 0.144545620f, 0.493872062f), LeftKnee = new float3(-0.035033847f, -0.504465001f, 0.100751772f), RightReach = new float3(-0.049104792f, -0.325137900f, 0.408123076f), LeftReach = new float3(0.021727108f, -0.868363546f, -0.213860274f), RightPalm = new float3(0.289697087f, 0.947957719f, -0.351135657f), LeftPalm = new float3(-0.418989075f, 0.924594750f, -0.250746380f), RightElbow = new float3(0.175536375f, -0.245578252f, -0.152028108f), LeftElbow = new float3(-0.153812091f, -0.282389325f, -0.104078587f), RightArmReach = new float3(0.222092469f, -0.522113216f, -0.047884474f), LeftArmReach = new float3(-0.168707819f, -0.531867984f, 0.060309578f), PelvisRotation = new quaternion(-0.084058097f, -0.105832309f, 0.087072234f, 0.986991482f), SpineRotation = new quaternion(0.113383244f, -0.053625788f, 0.039348405f, 0.991322459f), ChestRotation = new quaternion(0.170130006f, -0.034119734f, 0.033547099f, 0.984259222f), RightFootRotation = new quaternion(-0.053225562f, -0.089594296f, -0.044617124f, 0.993553830f), LeftFootRotation = new quaternion(0.071135921f, 0.019765149f, 0.015378637f, 0.997152204f), RightClavicleMotion = new quaternion(0.062598502f, -0.041009314f, -0.224168487f, 0.971672863f), LeftClavicleMotion = new quaternion(0.049851822f, 0.092710949f, 0.163106238f, 0.980976978f), Pitch = math.radians(7.991615810f), Pelvis = math.radians(-18.817292033f) };
                case 15: return new SourceKey { T = 165f/420f, Hips = new float3(-0.021518889f, 1.021669030f, -0.345012367f), RightAnkle = new float3(0.016317186f, 0.719688324f, 0.053530768f), LeftAnkle = new float3(-0.096668455f, 0.138951568f, -0.603767126f), RightSole = new float3(0.015414135f, 0.612525949f, 0.133672402f), LeftSole = new float3(-0.097288214f, 0.019691744f, -0.544083424f), RightKnee = new float3(0.025759786f, 0.142807217f, 0.494778495f), LeftKnee = new float3(-0.039716623f, -0.507657667f, 0.081052517f), RightReach = new float3(-0.053576467f, -0.321839529f, 0.383271296f), LeftReach = new float3(0.016262976f, -0.862858638f, -0.243482921f), RightPalm = new float3(0.293316269f, 0.941596524f, -0.308815681f), LeftPalm = new float3(-0.407236913f, 0.916320904f, -0.231375999f), RightElbow = new float3(0.177455500f, -0.243267337f, -0.153508275f), LeftElbow = new float3(-0.150336381f, -0.279168591f, -0.117038936f), RightArmReach = new float3(0.220580783f, -0.522011899f, -0.053875791f), LeftArmReach = new float3(-0.162790446f, -0.535257640f, 0.037065730f), PelvisRotation = new quaternion(-0.065188870f, -0.102864686f, 0.090027788f, 0.988465611f), SpineRotation = new quaternion(0.128482240f, -0.054983314f, 0.035592858f, 0.989546511f), ChestRotation = new quaternion(0.181273677f, -0.037014316f, 0.028699929f, 0.982316705f), RightFootRotation = new quaternion(-0.036591200f, -0.091588119f, -0.055563916f, 0.993572016f), LeftFootRotation = new quaternion(0.080672915f, 0.022617812f, 0.016959893f, 0.996339640f), RightClavicleMotion = new quaternion(0.062442197f, -0.046714185f, -0.220219640f, 0.972328168f), LeftClavicleMotion = new quaternion(0.051216201f, 0.089653362f, 0.168280664f, 0.980316680f), Pitch = math.radians(9.716725326f), Pelvis = math.radians(-16.674942589f) };
                case 16: return new SourceKey { T = 195f/420f, Hips = new float3(-0.007150721f, 1.191418032f, -0.239464163f), RightAnkle = new float3(0.013120625f, 0.716668698f, 0.063957793f), LeftAnkle = new float3(-0.117715033f, 0.224603633f, -0.509843301f), RightSole = new float3(0.020157861f, 0.603477985f, 0.133967286f), LeftSole = new float3(-0.101575507f, 0.088067165f, -0.515218028f), RightKnee = new float3(-0.011787770f, -0.062861997f, 0.511637220f), LeftKnee = new float3(-0.023176999f, -0.512140912f, -0.055115703f), RightReach = new float3(-0.072222232f, -0.487993140f, 0.287503593f), LeftReach = new float3(-0.018070734f, -0.953570594f, -0.254460774f), RightPalm = new float3(0.303447659f, 1.082477652f, -0.149205338f), LeftPalm = new float3(-0.359140966f, 1.072315637f, -0.154723120f), RightElbow = new float3(0.168309313f, -0.230708840f, -0.180775132f), LeftElbow = new float3(-0.151019561f, -0.247597117f, -0.173559794f), RightArmReach = new float3(0.190831607f, -0.518916162f, -0.103871041f), LeftArmReach = new float3(-0.156855215f, -0.538330974f, -0.103383429f), PelvisRotation = new quaternion(0.069975940f, -0.092590654f, 0.064096345f, 0.991172032f), SpineRotation = new quaternion(0.231391687f, -0.035479704f, -0.001989513f, 0.972211458f), ChestRotation = new quaternion(0.258210389f, -0.016850206f, -0.005000063f, 0.965928809f), RightFootRotation = new quaternion(0.008584236f, -0.093244882f, -0.021189727f, 0.995380680f), LeftFootRotation = new quaternion(0.355064448f, 0.015039812f, 0.088818270f, 0.930491460f), RightClavicleMotion = new quaternion(0.065580813f, -0.080544985f, -0.211038366f, 0.971943656f), LeftClavicleMotion = new quaternion(0.050457714f, 0.093258454f, 0.164628432f, 0.980639770f), Pitch = math.radians(21.909189836f), Pelvis = math.radians(-0.702504484f) };
                case 17: return new SourceKey { T = 240f/420f, Hips = new float3(-0.001245538f, 1.490569509f, -0.068747645f), RightAnkle = new float3(0.011153630f, 0.716690798f, 0.067630891f), LeftAnkle = new float3(-0.091778920f, 0.691650419f, -0.295597596f), RightSole = new float3(0.020849775f, 0.601799283f, 0.133958182f), LeftSole = new float3(-0.108606525f, 0.568260122f, -0.336933094f), RightKnee = new float3(-0.027743469f, -0.360588513f, 0.367517961f), LeftKnee = new float3(-0.082231331f, -0.486824306f, 0.148671888f), RightReach = new float3(-0.081288213f, -0.774706788f, 0.122031280f), LeftReach = new float3(0.003153998f, -0.798091013f, -0.212502694f), RightPalm = new float3(0.317626837f, 1.366032088f, 0.122660346f), LeftPalm = new float3(-0.355427788f, 1.447771167f, 0.106287938f), RightElbow = new float3(0.162615364f, -0.259096467f, -0.143734153f), LeftElbow = new float3(-0.169873198f, -0.240532011f, -0.165896626f), RightArmReach = new float3(0.169029132f, -0.532167592f, -0.021767038f), LeftArmReach = new float3(-0.189553062f, -0.493717840f, -0.007799847f), PelvisRotation = new quaternion(0.116628174f, -0.087464195f, 0.000699448f, 0.989316630f), SpineRotation = new quaternion(0.217700030f, -0.070068275f, -0.041597514f, 0.972608236f), ChestRotation = new quaternion(0.226998982f, -0.064069539f, -0.042890799f, 0.970838264f), RightFootRotation = new quaternion(0.023802332f, -0.092723515f, -0.010691562f, 0.995349933f), LeftFootRotation = new quaternion(0.424591690f, -0.174558757f, -0.011981207f, 0.888317279f), RightClavicleMotion = new quaternion(0.064173984f, -0.081363228f, -0.206740863f, 0.972892564f), LeftClavicleMotion = new quaternion(0.045097112f, 0.086847696f, 0.151458338f, 0.983607696f), Pitch = math.radians(21.314067048f), Pelvis = math.radians(5.352936322f) };
                case 18: return new SourceKey { T = 285f/420f, Hips = new float3(-0.029392467f, 1.689399593f, 0.055261207f), RightAnkle = new float3(0.010932898f, 0.715743156f, 0.066383191f), LeftAnkle = new float3(-0.182805841f, 0.733298473f, 0.080266017f), RightSole = new float3(0.021528243f, 0.601984336f, 0.134642070f), LeftSole = new float3(-0.175462454f, 0.623581234f, 0.153093758f), RightKnee = new float3(-0.016162305f, -0.501967275f, 0.116751281f), LeftKnee = new float3(-0.059181513f, -0.489025129f, 0.152365348f), RightReach = new float3(-0.054145269f, -0.971449602f, 0.003754223f), LeftReach = new float3(-0.058942740f, -0.958307956f, 0.032372571f), RightPalm = new float3(0.286461634f, 1.606945292f, 0.248444494f), LeftPalm = new float3(-0.386677502f, 1.642974466f, 0.172527007f), RightElbow = new float3(0.155403109f, -0.282694094f, -0.100837320f), LeftElbow = new float3(-0.167137171f, -0.266629657f, -0.123320859f), RightArmReach = new float3(0.149137724f, -0.530649625f, 0.066386340f), LeftArmReach = new float3(-0.205018296f, -0.526826290f, 0.019324455f), PelvisRotation = new quaternion(0.069136717f, -0.052796475f, -0.020810615f, 0.995991749f), SpineRotation = new quaternion(0.110627717f, -0.053674830f, -0.043271471f, 0.991467650f), ChestRotation = new quaternion(0.124136322f, -0.054577431f, -0.030543756f, 0.990292157f), RightFootRotation = new quaternion(0.016111308f, -0.091612524f, -0.006795733f, 0.995641195f), LeftFootRotation = new quaternion(0.010934244f, 0.025055184f, 0.050465602f, 0.998351593f), RightClavicleMotion = new quaternion(0.062233008f, -0.066813920f, -0.208471643f, 0.973756914f), LeftClavicleMotion = new quaternion(0.043566044f, 0.077558246f, 0.150345658f, 0.984623228f), Pitch = math.radians(10.327492992f), Pelvis = math.radians(0.085493021f) };
                case 19: return new SourceKey { T = 1f, Hips = new float3(-0.073242068f, 1.698151720f, 0.118338797f), RightAnkle = new float3(0.012515976f, 0.718274044f, 0.065641032f), LeftAnkle = new float3(-0.188970633f, 0.707451701f, 0.085409172f), RightSole = new float3(0.019871806f, 0.603563285f, 0.133529636f), LeftSole = new float3(-0.184956032f, 0.598822646f, 0.159570137f), RightKnee = new float3(0.015070239f, -0.510343314f, 0.072012619f), LeftKnee = new float3(-0.017838616f, -0.513817431f, 0.039200244f), RightReach = new float3(-0.009002511f, -0.977810107f, -0.052566654f), LeftReach = new float3(-0.020968010f, -0.992767588f, -0.033060737f), RightPalm = new float3(0.278117212f, 1.609079911f, 0.207717304f), LeftPalm = new float3(-0.437769716f, 1.624815947f, 0.173912772f), RightElbow = new float3(0.131729322f, -0.295130097f, -0.098893144f), LeftElbow = new float3(-0.160650509f, -0.283825378f, -0.088706321f), RightArmReach = new float3(0.184977944f, -0.545862633f, 0.055323367f), LeftArmReach = new float3(-0.210590804f, -0.560881772f, 0.012440474f), PelvisRotation = new quaternion(0.023470152f, -0.013294931f, -0.022186373f, 0.999389895f), SpineRotation = new quaternion(0.032735774f, 0.003810635f, -0.029314408f, 0.999026783f), ChestRotation = new quaternion(0.055611617f, 0.009864588f, -0.035218617f, 0.997782385f), RightFootRotation = new quaternion(0.019484903f, -0.092120457f, -0.021593266f, 0.995323008f), LeftFootRotation = new quaternion(0.003408943f, 0.064393823f, 0.008037080f, 0.997886376f), RightClavicleMotion = new quaternion(0.063112264f, -0.046234347f, -0.222569577f, 0.971772613f), LeftClavicleMotion = new quaternion(0.045147902f, 0.054820803f, 0.165090844f, 0.983718130f), Pitch = math.radians(2.284829869f), Pelvis = math.radians(-5.161235585f) };
                default:return LowerKey(LowerKeyCount-1);
            }
        }
        private static float LowerHeightBlend(float height,float legLength)
        {
            if(height>=SourceHeightOverLeg*legLength) return 0f;
            if(height<=LowerHeightOverLeg*legLength) return 1f;
            return (SourceHeightOverLeg*legLength-height)/((SourceHeightOverLeg-LowerHeightOverLeg)*legLength);
        }
        public static float LowerReferenceBlend(in UHPAMantlePlan p)=>LowerHeightBlend(p.Height,p.ReferenceLegLength);
        // I1 ankle peak upward velocity (f824) is a kinematic rise landmark; estimated toe first
        // crosses the face at f855. The markers are ground proxies, not a calibrated shoe outline.
        private static float LowLeadRise(in UHPAMantlePlan p)=>math.lerp(Key(2).T,(30f+75f*16f/82f)/420f,LowerReferenceBlend(p));
        private static float LowLeadCross(in UHPAMantlePlan p)=>math.lerp(math.lerp(LeadOff,LeadOn,.8f),(30f+75f*47f/82f)/420f,LowerReferenceBlend(p));
        private static float LowTrailOff(in UHPAMantlePlan p)=>math.lerp(TrailOff,195f/420f,LowerReferenceBlend(p));
        private static float LowTrailRise(in UHPAMantlePlan p)=>math.lerp(195f/420f,240f/420f,LowerReferenceBlend(p));
        private static float LowerFrame(int index)
        {
            if(index<=8) return 740f+5f*index;
            switch(index)
            {
                case 9:return 808f;case 10:return 824f;case 11:return 850f;case 12:return 855f;case 13:return 865f;case 14:return 890f;
                case 15:return 895f;case 16:return 915f;case 17:return 950f;case 18:return 990f;
                default:return 1020f;
            }
        }
        /// <summary>Original I1 frame sampled by the lower-body track. Contribution is separately
        /// reported by LowerReferenceBlend; SourceLowFrame continues to identify the I7 upper track.</summary>
        public static float SourceLowerFrame(in UHPAMantlePlan p,float time)
        {
            float source=SourceTime(p,time,false);int i=0;
            for(;i<LowerKeyCount-2&&source>LowerKey(i+1).T;i++) { }
            float u=math.saturate((source-LowerKey(i).T)/(LowerKey(i+1).T-LowerKey(i).T));
            return math.lerp(LowerFrame(i),LowerFrame(i+1),u);
        }

        private static SourceKey LowerSource(float time)
        {
            int i=0;for(;i<LowerKeyCount-2&&time>LowerKey(i+1).T;i++) { }
            var a=LowerKey(i);var b=LowerKey(i+1);
            float u=math.saturate((time-a.T)/(b.T-a.T));
            return Interpolate(a,b,u,time);
        }
        private static SourceKey LowBodySource(in UHPAMantlePlan p,float time)
        {
            var upper=LowSource(time);float weight=LowerReferenceBlend(p);
            if(weight<=0f) return upper;
            var measured=LowerSource(time);
            // Normalize the whole lower capture to the loaded I7 upper-body frame in XZ. Its
            // hip-relative joint geometry and measured I1 height remain unchanged.
            float3 alignment=upper.Hips-measured.Hips;alignment.y=0f;
            measured.Hips.x=upper.Hips.x;measured.Hips.z=upper.Hips.z;
            measured.RightAnkle+=alignment;measured.LeftAnkle+=alignment;
            measured.RightSole+=alignment;measured.LeftSole+=alignment;
            var lower=Interpolate(upper,measured,weight,time);
            upper.Hips=lower.Hips;upper.Pelvis=lower.Pelvis;upper.PelvisRotation=lower.PelvisRotation;
            upper.RightKnee=lower.RightKnee;upper.LeftKnee=lower.LeftKnee;
            upper.RightReach=lower.RightReach;upper.LeftReach=lower.LeftReach;
            upper.RightAnkle=lower.RightAnkle;upper.LeftAnkle=lower.LeftAnkle;
            upper.RightSole=lower.RightSole;upper.LeftSole=lower.LeftSole;
            upper.RightFootRotation=lower.RightFootRotation;upper.LeftFootRotation=lower.LeftFootRotation;
            // Posture follows the measured I1 trunk once both hands have let go. I7's hands-free
            // 87 degree fold belongs to a different (crawling) take; I1 peaks near 22 degrees.
            float openTorso=Smooth(math.saturate((time-(LeftRelease-.05f))/.2f));
            if(openTorso>0f)
            {
                upper.SpineRotation=math.slerp(upper.SpineRotation,lower.SpineRotation,openTorso);
                upper.ChestRotation=math.slerp(upper.ChestRotation,lower.ChestRotation,openTorso);
                upper.Pitch=math.lerp(upper.Pitch,lower.Pitch,openTorso);
            }
            return upper;
        }

        private static SourceKey LowPrelude(int i)
        {
            switch(i)
            {
                case 0: return new SourceKey { T = -0.095238095f, Hips = new float3(-0.014268080f, 1.099712813f, -1.121839808f), RightSole = new float3(0.091973291f, 0.016362237f, -0.931682992f), LeftSole = new float3(-0.110384198f, -0.001404189f, -1.138409580f), RightAnkle = new float3(0.093843815f, 0.130420008f, -1.006277285f), LeftAnkle = new float3(-0.088366688f, 0.114428066f, -1.211131070f), RightKnee = new float3(0.032460129f, -0.485390943f, 0.170895289f), LeftKnee = new float3(-0.002813142f, -0.515475273f, 0.011855665f), RightPalm = new float3(0.351824608f, 1.081693017f, -0.974991913f), LeftPalm = new float3(-0.297543327f, 1.047913328f, -0.816978016f), RightReach = new float3(0.013399323f, -0.966487640f, 0.117910861f), LeftReach = new float3(0.020613963f, -0.988089911f, -0.091639601f), RightElbow = new float3(0.180052810f, -0.263363896f, -0.111600566f), LeftElbow = new float3(-0.171896272f, -0.289300550f, -0.031481832f), RightArmReach = new float3(0.209589213f, -0.499088074f, 0.070186852f), LeftArmReach = new float3(-0.129392810f, -0.491766444f, 0.184587532f), PelvisRotation = new quaternion(0.051632241f, 0.030994702f, -0.002291574f, 0.998182443f), SpineRotation = new quaternion(0.087267978f, 0.063128368f, 0.044752465f, 0.993174872f), ChestRotation = new quaternion(0.136715557f, 0.073827361f, 0.037715828f, 0.987135195f), RightFootRotation = new quaternion(0.016448655f, 0.044480763f, -0.069615238f, 0.996445996f), LeftFootRotation = new quaternion(0.000460926f, 0.020682197f, 0.011577632f, 0.999718957f), RightClavicleMotion = new quaternion(0.056772942f, -0.051453699f, -0.162523074f, 0.983725368f), LeftClavicleMotion = new quaternion(0.068451959f, 0.091593410f, 0.224979222f, 0.967630780f), Pitch = math.radians(9.002290081f), Pelvis = math.radians(-1.950069517f) };
                case 1: return new SourceKey { T = -0.083333333f, Hips = new float3(-0.012844608f, 1.094641695f, -1.083784181f), RightSole = new float3(0.080433689f, 0.009190358f, -0.837289172f), LeftSole = new float3(-0.110079174f, -0.000744849f, -1.137504088f), RightAnkle = new float3(0.077514885f, 0.119023052f, -0.917452422f), LeftAnkle = new float3(-0.087934706f, 0.115888241f, -1.209054566f), RightKnee = new float3(0.019684427f, -0.489640512f, 0.160399250f), LeftKnee = new float3(-0.003836574f, -0.515593269f, 0.003476950f), RightPalm = new float3(0.346272314f, 1.086302478f, -0.922507055f), LeftPalm = new float3(-0.291370035f, 1.055611152f, -0.749234481f), RightReach = new float3(-0.004338444f, -0.973336897f, 0.169640715f), LeftReach = new float3(0.019607839f, -0.981035200f, -0.128579340f), RightElbow = new float3(0.181886368f, -0.263613935f, -0.107978166f), LeftElbow = new float3(-0.177948431f, -0.286934228f, -0.015406061f), RightArmReach = new float3(0.202848196f, -0.490464086f, 0.085889221f), LeftArmReach = new float3(-0.126162077f, -0.479083587f, 0.207936166f), PelvisRotation = new quaternion(0.050141098f, 0.036235458f, 0.000201367f, 0.998084576f), SpineRotation = new quaternion(0.088028151f, 0.071325054f, 0.046072119f, 0.992492388f), ChestRotation = new quaternion(0.137331138f, 0.083239572f, 0.036535740f, 0.986345007f), RightFootRotation = new quaternion(-0.012264396f, 0.057074570f, -0.059183738f, 0.996538691f), LeftFootRotation = new quaternion(0.005704098f, 0.018672219f, 0.012569111f, 0.999730378f), RightClavicleMotion = new quaternion(0.055700498f, -0.054712504f, -0.158194797f, 0.984316211f), LeftClavicleMotion = new quaternion(0.068827638f, 0.101232664f, 0.221383721f, 0.967472972f), Pitch = math.radians(9.048379799f), Pelvis = math.radians(-2.124607663f) };
                case 2: return new SourceKey { T = -0.071428571f, Hips = new float3(-0.011131994f, 1.088047017f, -1.043504380f), RightSole = new float3(0.079213907f, 0.001709449f, -0.814215823f), LeftSole = new float3(-0.109468510f, 0.002024097f, -1.137619314f), RightAnkle = new float3(0.059771504f, 0.113373397f, -0.888454067f), LeftAnkle = new float3(-0.088524173f, 0.120800264f, -1.206133694f), RightKnee = new float3(0.014018189f, -0.490081902f, 0.159644753f), LeftKnee = new float3(-0.005799797f, -0.515585040f, 0.001286715f), RightPalm = new float3(0.338208180f, 1.090449939f, -0.862644164f), LeftPalm = new float3(-0.284235276f, 1.062540353f, -0.684708813f), RightReach = new float3(-0.023726594f, -0.972989508f, 0.160165414f), LeftReach = new float3(0.017237912f, -0.968930865f, -0.167744416f), RightElbow = new float3(0.185324998f, -0.264813074f, -0.098807504f), LeftElbow = new float3(-0.183179272f, -0.284034540f, 0.001994183f), RightArmReach = new float3(0.191664812f, -0.480501854f, 0.108371428f), LeftArmReach = new float3(-0.123818655f, -0.466551996f, 0.231447116f), PelvisRotation = new quaternion(0.046030177f, 0.046005762f, 0.002901893f, 0.997875880f), SpineRotation = new quaternion(0.084866355f, 0.077231155f, 0.042765541f, 0.992473757f), ChestRotation = new quaternion(0.134472503f, 0.087556662f, 0.036769166f, 0.986356429f), RightFootRotation = new quaternion(0.002547475f, 0.086168781f, -0.002492366f, 0.996274179f), LeftFootRotation = new quaternion(0.019257469f, 0.018637590f, 0.018115813f, 0.999476667f), RightClavicleMotion = new quaternion(0.056037871f, -0.060056640f, -0.156754820f, 0.984215872f), LeftClavicleMotion = new quaternion(0.068834379f, 0.108862879f, 0.217924842f, 0.967429307f), Pitch = math.radians(8.657539862f), Pelvis = math.radians(-2.603312806f) };
                case 3: return new SourceKey { T = -0.059523810f, Hips = new float3(-0.007673402f, 1.082253042f, -1.003524842f), RightSole = new float3(0.079548500f, -0.000763737f, -0.817201935f), LeftSole = new float3(-0.107894391f, 0.009626441f, -1.138616607f), RightAnkle = new float3(0.055711473f, 0.111456806f, -0.889260741f), LeftAnkle = new float3(-0.091255978f, 0.134353084f, -1.199328819f), RightKnee = new float3(0.013492599f, -0.490260024f, 0.159142346f), LeftKnee = new float3(-0.011533787f, -0.515294398f, 0.014208530f), RightPalm = new float3(0.327181226f, 1.094392354f, -0.796056205f), LeftPalm = new float3(-0.277451330f, 1.070678227f, -0.624442306f), RightReach = new float3(-0.031110802f, -0.971122121f, 0.121634012f), LeftReach = new float3(0.010913101f, -0.947574073f, -0.203173887f), RightElbow = new float3(0.189724332f, -0.267339206f, -0.082271919f), LeftElbow = new float3(-0.187904166f, -0.280360109f, 0.018013208f), RightArmReach = new float3(0.176291349f, -0.470674845f, 0.136723802f), LeftArmReach = new float3(-0.123801568f, -0.454410051f, 0.252709667f), PelvisRotation = new quaternion(0.042443309f, 0.058424976f, 0.013017644f, 0.997304181f), SpineRotation = new quaternion(0.080111778f, 0.083806128f, 0.036471681f, 0.992586748f), ChestRotation = new quaternion(0.128378571f, 0.092011640f, 0.035710309f, 0.986801690f), RightFootRotation = new quaternion(0.010342296f, 0.086891836f, 0.017467031f, 0.996010918f), LeftFootRotation = new quaternion(0.057806665f, 0.015702185f, 0.040597711f, 0.997378392f), RightClavicleMotion = new quaternion(0.057861780f, -0.073032315f, -0.155999726f, 0.983352623f), LeftClavicleMotion = new quaternion(0.069246687f, 0.114969539f, 0.216327417f, 0.967051886f), Pitch = math.radians(8.072513113f), Pelvis = math.radians(-2.966421023f) };
                case 4: return new SourceKey { T = -0.047619048f, Hips = new float3(-0.003414108f, 1.078683242f, -0.964279282f), RightSole = new float3(0.079890312f, -0.001775801f, -0.816897201f), LeftSole = new float3(-0.108980578f, 0.028273067f, -1.133802232f), RightAnkle = new float3(0.056358875f, 0.110295089f, -0.888971746f), LeftAnkle = new float3(-0.099517801f, 0.164358322f, -1.174059100f), RightKnee = new float3(0.011166722f, -0.492898366f, 0.150962686f), LeftKnee = new float3(-0.022213535f, -0.512326039f, 0.053775603f), RightPalm = new float3(0.310560230f, 1.100277164f, -0.725331596f), LeftPalm = new float3(-0.272154563f, 1.080692491f, -0.569166410f), RightReach = new float3(-0.034558513f, -0.970487227f, 0.084308516f), LeftReach = new float3(-0.001772198f, -0.912225847f, -0.218780797f), RightElbow = new float3(0.191629494f, -0.271675233f, -0.060868278f), LeftElbow = new float3(-0.191943386f, -0.276522269f, 0.030453465f), RightArmReach = new float3(0.154260417f, -0.461100441f, 0.167619348f), LeftArmReach = new float3(-0.125535632f, -0.443607792f, 0.269529585f), PelvisRotation = new quaternion(0.038888785f, 0.067444267f, 0.022103102f, 0.996719813f), SpineRotation = new quaternion(0.076130646f, 0.088220502f, 0.030812170f, 0.992709362f), ChestRotation = new quaternion(0.122423810f, 0.095054055f, 0.031248016f, 0.987421237f), RightFootRotation = new quaternion(0.009837084f, 0.081397164f, 0.020027497f, 0.996431951f), LeftFootRotation = new quaternion(0.153731165f, 0.009250610f, 0.078561771f, 0.984941218f), RightClavicleMotion = new quaternion(0.058320128f, -0.088549782f, -0.151072292f, 0.982819852f), LeftClavicleMotion = new quaternion(0.069463322f, 0.120581588f, 0.214499924f, 0.966759903f), Pitch = math.radians(7.538720594f), Pelvis = math.radians(-3.306210412f) };
                case 5: return new SourceKey { T = -0.035714286f, Hips = new float3(-0.000211297f, 1.077960386f, -0.928636885f), RightSole = new float3(0.079192210f, -0.002158241f, -0.816867040f), LeftSole = new float3(-0.116914805f, 0.067851803f, -1.121446613f), RightAnkle = new float3(0.056334813f, 0.109745096f, -0.889181425f), LeftAnkle = new float3(-0.110535817f, 0.210324639f, -1.121278358f), RightKnee = new float3(0.011829693f, -0.497488786f, 0.135011828f), LeftKnee = new float3(-0.029527121f, -0.501225764f, 0.117320542f), RightPalm = new float3(0.288352639f, 1.111001941f, -0.654114314f), LeftPalm = new float3(-0.268090159f, 1.092183521f, -0.517784950f), RightReach = new float3(-0.037564482f, -0.971810826f, 0.050138316f), LeftReach = new float3(-0.016213929f, -0.864040209f, -0.203324328f), RightElbow = new float3(0.194032167f, -0.274416410f, -0.035796566f), LeftElbow = new float3(-0.194739406f, -0.273378977f, 0.039683004f), RightArmReach = new float3(0.128218293f, -0.449430318f, 0.197706365f), LeftArmReach = new float3(-0.126690264f, -0.434240089f, 0.282536807f), PelvisRotation = new quaternion(0.039729426f, 0.076648160f, 0.029624562f, 0.995825797f), SpineRotation = new quaternion(0.074780032f, 0.090948413f, 0.026602259f, 0.992687591f), ChestRotation = new quaternion(0.120780364f, 0.095893905f, 0.026209135f, 0.987688991f), RightFootRotation = new quaternion(0.007975807f, 0.081884426f, 0.016783604f, 0.996468584f), LeftFootRotation = new quaternion(0.298006549f, 0.011090357f, 0.087427881f, 0.950486963f), RightClavicleMotion = new quaternion(0.057618389f, -0.106281541f, -0.143178742f, 0.982285194f), LeftClavicleMotion = new quaternion(0.068831808f, 0.128772596f, 0.209579204f, 0.966827988f), Pitch = math.radians(7.397570301f), Pelvis = math.radians(-3.136254585f) };
                case 6: return new SourceKey { T = -0.023809524f, Hips = new float3(0.002046241f, 1.078727726f, -0.895463322f), RightSole = new float3(0.078998170f, -0.002325409f, -0.817577097f), LeftSole = new float3(-0.123789315f, 0.111984036f, -1.085191071f), RightAnkle = new float3(0.056212274f, 0.109839115f, -0.889597570f), LeftAnkle = new float3(-0.114374882f, 0.249010493f, -1.057541041f), RightKnee = new float3(0.012099117f, -0.502241262f, 0.116062714f), LeftKnee = new float3(-0.030262814f, -0.485546955f, 0.170855330f), RightPalm = new float3(0.262965869f, 1.125246011f, -0.582778693f), LeftPalm = new float3(-0.265255766f, 1.105033411f, -0.467442357f), RightReach = new float3(-0.039612741f, -0.973905697f, 0.018680786f), LeftReach = new float3(-0.022642348f, -0.824700146f, -0.174892753f), RightElbow = new float3(0.195504123f, -0.275592626f, -0.007815688f), LeftElbow = new float3(-0.197025482f, -0.270385889f, 0.048027834f), RightArmReach = new float3(0.101461643f, -0.435732722f, 0.226696816f), LeftArmReach = new float3(-0.126981269f, -0.424786899f, 0.294480850f), PelvisRotation = new quaternion(0.042109366f, 0.088269870f, 0.036574775f, 0.994533819f), SpineRotation = new quaternion(0.075985753f, 0.094252757f, 0.024120195f, 0.992351147f), ChestRotation = new quaternion(0.120917286f, 0.096685194f, 0.022468770f, 0.987687267f), RightFootRotation = new quaternion(0.009508875f, 0.083088591f, 0.015684014f, 0.996373363f), LeftFootRotation = new quaternion(0.377179433f, 0.015962400f, 0.068094287f, 0.923495558f), RightClavicleMotion = new quaternion(0.056653829f, -0.127575771f, -0.134442627f, 0.981040237f), LeftClavicleMotion = new quaternion(0.067308978f, 0.136867029f, 0.202736045f, 0.967282282f), Pitch = math.radians(7.522405688f), Pelvis = math.radians(-2.770899205f) };
                case 7: return new SourceKey { T = -0.011904762f, Hips = new float3(0.002135208f, 1.081274406f, -0.864258153f), RightSole = new float3(0.078722704f, -0.002337971f, -0.817704495f), LeftSole = new float3(-0.127485125f, 0.124693077f, -1.004432263f), RightAnkle = new float3(0.055940660f, 0.110082406f, -0.889433167f), LeftAnkle = new float3(-0.112605792f, 0.261620432f, -0.982081747f), RightKnee = new float3(0.012060086f, -0.506505903f, 0.095757778f), LeftKnee = new float3(-0.024201853f, -0.470923072f, 0.208588010f), RightPalm = new float3(0.235105508f, 1.141158359f, -0.512047582f), LeftPalm = new float3(-0.263690498f, 1.117819617f, -0.417519171f), RightReach = new float3(-0.039644241f, -0.976322262f, -0.010185352f), LeftReach = new float3(-0.021291306f, -0.814523711f, -0.132813257f), RightElbow = new float3(0.195412212f, -0.274848567f, 0.022507214f), LeftElbow = new float3(-0.199107821f, -0.267281348f, 0.056133758f), RightArmReach = new float3(0.075050755f, -0.421352047f, 0.253883105f), LeftArmReach = new float3(-0.127022308f, -0.415644245f, 0.305687525f), PelvisRotation = new quaternion(0.044440967f, 0.099861153f, 0.036564282f, 0.993335695f), SpineRotation = new quaternion(0.080583599f, 0.096323241f, 0.023690812f, 0.991799810f), ChestRotation = new quaternion(0.124024040f, 0.095581086f, 0.020952741f, 0.987442796f), RightFootRotation = new quaternion(0.011073414f, 0.084313602f, 0.014863549f, 0.996266867f), LeftFootRotation = new quaternion(0.358143100f, 0.019186611f, 0.046077761f, 0.932331611f), RightClavicleMotion = new quaternion(0.056206621f, -0.149708303f, -0.127574423f, 0.978852903f), LeftClavicleMotion = new quaternion(0.065990113f, 0.147144756f, 0.195937531f, 0.967265325f), Pitch = math.radians(7.956887640f), Pelvis = math.radians(-2.466467676f) };
                default: return Key(0);
            }
        }
        private static SourceKey Key(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.000000000f, Hips = new float3(0.000000000f, 1.083999020f, -0.835243796f), RightSole = new float3(0.078249171f, -0.002274065f, -0.817514137f), LeftSole = new float3(-0.122997930f, 0.106573371f, -0.887113511f), RightKnee = new float3(0.012011932f, -0.509953977f, 0.075272051f), LeftKnee = new float3(-0.012069990f, -0.458333302f, 0.235898553f), RightPalm = new float3(0.206030724f, 1.157650801f, -0.442272933f), LeftPalm = new float3(-0.263394217f, 1.129893192f, -0.365963210f), RightReach = new float3(-0.037455514f, -0.978469013f, -0.037294946f), LeftReach = new float3(-0.016203949f, -0.833935655f, -0.069928978f), RightElbow = new float3(0.192715755f, -0.272917601f, 0.051096609f), LeftElbow = new float3(-0.200598110f, -0.264195713f, 0.064770872f), RightArmReach = new float3(0.050112957f, -0.407038446f, 0.277284570f), LeftArmReach = new float3(-0.126666232f, -0.406230263f, 0.317446983f), PelvisRotation = new quaternion(0.051035444f, 0.109011319f, 0.033413884f, 0.992167036f), SpineRotation = new quaternion(0.088726591f, 0.098148696f, 0.024168040f, 0.990913887f), ChestRotation = new quaternion(0.128668971f, 0.094758244f, 0.022160895f, 0.986901244f), Pitch = math.radians(8.762036659f), Pelvis = math.radians(-1.718904016f), RightFootRotation = new quaternion(0.0111903020764f, 0.0854499030658f, 0.0129117589531f, 0.996195953458f), LeftFootRotation = new quaternion(0.276614958188f, 0.0249694227092f, 0.0482844662174f, 0.959442183333f), RightClavicleMotion = new quaternion(0.0551330454322f, -0.176094366913f, -0.119396112511f, 0.975548917051f), LeftClavicleMotion = new quaternion(0.0644196181433f, 0.156960777448f, 0.1890630838f, 0.967196245591f), RightAnkle = new float3(0.0557229595419f, 0.110225949465f, -0.889259234208f), LeftAnkle = new float3(-0.109382422407f, 0.245367422085f, -0.888452281372f) }; // source frame 540
                case 1: return new SourceKey { T = 0.142857143f, Hips = new float3(-0.049176499f, 1.110666872f, -0.461727042f), RightSole = new float3(0.304838407f, 0.466591619f, -0.536545130f), LeftSole = new float3(-0.033488107f, 0.006394917f, -0.389786816f), RightKnee = new float3(0.433007281f, -0.189052616f, 0.206463146f), LeftKnee = new float3(0.082192952f, -0.493263709f, 0.125691921f), RightPalm = new float3(0.065849711f, 1.054148625f, 0.034528347f), LeftPalm = new float3(-0.301359383f, 1.068949464f, -0.030745399f), RightReach = new float3(0.230987442f, -0.548990215f, -0.047027693f), LeftReach = new float3(0.091319207f, -0.950666161f, -0.033444512f), RightElbow = new float3(0.185953022f, -0.266874356f, 0.091835689f), LeftElbow = new float3(-0.146631026f, -0.294327002f, -0.078135781f), RightArmReach = new float3(0.064870774f, -0.513617481f, 0.209911396f), LeftArmReach = new float3(-0.029613613f, -0.429250639f, 0.161838155f), PelvisRotation = new quaternion(0.097448552f, 0.241834364f, 0.173958713f, 0.949609544f), SpineRotation = new quaternion(0.202998538f, 0.161993264f, 0.124708859f, 0.957599852f), ChestRotation = new quaternion(0.240447893f, 0.137867370f, 0.099086895f, 0.955698272f), Pitch = math.radians(22.902116934f), Pelvis = math.radians(8.345665783f), RightFootRotation = new quaternion(0.168780144117f, 0.406038013464f, -0.0137362212567f, 0.898029905293f), LeftFootRotation = new quaternion(0.0330048324713f, 0.191923440767f, 0.020914871076f, 0.980631756617f), RightClavicleMotion = new quaternion(-0.000796641534179f, -0.337845954532f, -0.0194635695202f, 0.940999811812f), LeftClavicleMotion = new quaternion(0.0409722892385f, 0.135954828609f, 0.136531554809f, 0.980406390551f), RightAnkle = new float3(0.262208086998f, 0.594923717839f, -0.546368388876f), LeftAnkle = new float3(-0.0382544364109f, 0.126753651163f, -0.457557900744f) }; // source frame 600
                case 2: return new SourceKey { T = 0.178571429f, Hips = new float3(-0.038722879f, 1.166093302f, -0.394390158f), RightSole = new float3(0.484116479f, 0.786620265f, -0.315155189f), LeftSole = new float3(-0.034186633f, 0.027041402f, -0.386978122f), RightKnee = new float3(0.445064154f, 0.118719886f, 0.231703939f), LeftKnee = new float3(0.078275463f, -0.502820706f, 0.083111473f), RightPalm = new float3(0.066954134f, 1.053696299f, 0.035067373f), LeftPalm = new float3(-0.303380895f, 1.067603805f, -0.028484129f), RightReach = new float3(0.359154199f, -0.332674971f, 0.078449710f), LeftReach = new float3(0.072962072f, -0.959761117f, -0.077518300f), RightElbow = new float3(0.182007889f, -0.279559224f, 0.054350813f), LeftElbow = new float3(-0.135141261f, -0.284967678f, -0.121509276f), RightArmReach = new float3(0.083389373f, -0.551648375f, 0.130026670f), LeftArmReach = new float3(-0.012184935f, -0.464871078f, 0.083433304f), PelvisRotation = new quaternion(0.070885463f, 0.262395469f, 0.249294336f, 0.929503202f), SpineRotation = new quaternion(0.217532273f, 0.180126861f, 0.150408397f, 0.947423526f), ChestRotation = new quaternion(0.259606689f, 0.155857428f, 0.107993811f, 0.946916134f), Pitch = math.radians(25.257502305f), Pelvis = math.radians(8.581284349f), RightFootRotation = new quaternion(-0.0389841206631f, 0.41752271566f, 0.127309998542f, 0.898858823462f), LeftFootRotation = new quaternion(0.144549638069f, 0.189538074621f, 0.0404366007836f, 0.970332727326f), RightClavicleMotion = new quaternion(-0.00834786522461f, -0.347905072031f, -0.00981397397186f, 0.937441230113f), LeftClavicleMotion = new quaternion(0.0367963092038f, 0.120186289761f, 0.128203316877f, 0.983750576581f), RightAnkle = new float3(0.393269261205f, 0.878827880055f, -0.356145694373f), LeftAnkle = new float3(-0.0385987480842f, 0.1609226365f, -0.431703210372f) }; // source frame 615
                case 3: return new SourceKey { T = 0.250000000f, Hips = new float3(-0.015246717f, 1.204527039f, -0.284493693f), RightSole = new float3(0.460036992f, 1.017241086f, 0.072571244f), LeftSole = new float3(-0.031796064f, 0.063138276f, -0.370301910f), RightKnee = new float3(0.301085832f, 0.298540484f, 0.293400968f), LeftKnee = new float3(0.081126776f, -0.503667188f, 0.074840081f), RightPalm = new float3(0.065272172f, 1.052976943f, 0.032640736f), LeftPalm = new float3(-0.307033215f, 1.066984387f, -0.028840315f), RightReach = new float3(0.385509147f, -0.177677277f, 0.266679367f), LeftReach = new float3(0.078424297f, -0.947410348f, -0.119349002f), RightElbow = new float3(0.179156864f, -0.286365311f, 0.011487783f), LeftElbow = new float3(-0.134637396f, -0.262527965f, -0.164882024f), RightArmReach = new float3(0.087881173f, -0.570984120f, 0.023563985f), LeftArmReach = new float3(-0.012705022f, -0.491204712f, -0.015468522f), PelvisRotation = new quaternion(0.006333777f, 0.194512670f, 0.293013687f, 0.936091707f), SpineRotation = new quaternion(0.221879404f, 0.148944697f, 0.169429219f, 0.948619390f), ChestRotation = new quaternion(0.280087551f, 0.141704303f, 0.098113129f, 0.944375279f), Pitch = math.radians(24.953208391f), Pelvis = math.radians(-0.755387044f), RightFootRotation = new quaternion(-0.246884267471f, 0.046674306068f, -0.00459741441936f, 0.967909361154f), LeftFootRotation = new quaternion(0.335006849882f, 0.14786695852f, -0.00640702125428f, 0.930518523829f), RightClavicleMotion = new quaternion(-0.0204799485899f, -0.355608327016f, 0.0061373256395f, 0.934390508672f), LeftClavicleMotion = new quaternion(0.0319322707619f, 0.137517684828f, 0.112690869363f, 0.983549685784f), RightAnkle = new float3(0.44416972125f, 1.07750839884f, -0.0487217625504f), LeftAnkle = new float3(-0.0107297104851f, 0.206458053571f, -0.372935258441f) }; // source frame 645
                case 4: return new SourceKey { T = 0.392857143f, Hips = new float3(0.090357091f, 1.253103011f, -0.154980009f), RightSole = new float3(0.456784931f, 1.010021139f, 0.059119926f), LeftSole = new float3(-0.010786263f, 0.103271935f, -0.348451267f), RightKnee = new float3(0.262244838f, 0.210711760f, 0.390757503f), LeftKnee = new float3(-0.002359589f, -0.515125911f, 0.022426673f), RightPalm = new float3(0.182677676f, 1.113436166f, 0.458846753f), LeftPalm = new float3(-0.303373708f, 1.065370067f, -0.034971267f), RightReach = new float3(0.263382114f, -0.194182998f, 0.124893559f), LeftReach = new float3(-0.004778387f, -0.963685800f, -0.160365206f), RightElbow = new float3(0.235172745f, -0.198553794f, 0.139658201f), LeftElbow = new float3(-0.111846660f, -0.207825168f, -0.241936493f), RightArmReach = new float3(0.151363911f, -0.477488615f, 0.207896005f), LeftArmReach = new float3(-0.066790969f, -0.486988287f, -0.144351194f), PelvisRotation = new quaternion(0.106167908f, 0.072221608f, 0.266714651f, 0.955183600f), SpineRotation = new quaternion(0.346515269f, -0.006275139f, 0.169977869f, 0.922494073f), ChestRotation = new quaternion(0.403925148f, -0.033080870f, 0.139956466f, 0.903417024f), Pitch = math.radians(37.368772537f), Pelvis = math.radians(6.986352026f), RightFootRotation = new quaternion(-0.0839092796545f, 0.0519447804508f, 0.0241290916423f, 0.994825994588f), LeftFootRotation = new quaternion(0.450474618749f, 0.0827871163313f, 0.0510471485967f, 0.887475689725f), RightClavicleMotion = new quaternion(-0.0286167346157f, -0.310511117216f, 0.0261228300218f, 0.949779725166f), LeftClavicleMotion = new quaternion(0.0344387240532f, 0.0845508692496f, 0.128102363442f, 0.9875499528f), RightAnkle = new float3(0.435833657379f, 1.10607237079f, -0.0346702068584f), LeftAnkle = new float3(0.00348425277536f, 0.242264852995f, -0.310761457462f) }; // source frame 705
                case 5: return new SourceKey { T = 0.464285714f, Hips = new float3(0.235039646f, 1.473974665f, -0.089989628f), RightSole = new float3(0.455712040f, 1.037280072f, 0.057036367f), LeftSole = new float3(0.090321996f, 0.316269748f, -0.190639888f), RightKnee = new float3(0.160183870f, -0.108169002f, 0.478020734f), LeftKnee = new float3(-0.059566545f, -0.512105848f, 0.007915477f), RightPalm = new float3(0.159326430f, 1.120654501f, 0.513571406f), LeftPalm = new float3(-0.300750080f, 1.069297887f, -0.032683966f), RightReach = new float3(0.137420055f, -0.340607325f, 0.053663655f), LeftReach = new float3(-0.038419666f, -0.989952748f, -0.068503400f), RightElbow = new float3(0.242925668f, -0.189179158f, 0.139400889f), LeftElbow = new float3(-0.134323614f, -0.190181111f, -0.244995008f), RightArmReach = new float3(0.124198257f, -0.463221160f, 0.122379246f), LeftArmReach = new float3(-0.124727735f, -0.487779534f, -0.216219142f), PelvisRotation = new quaternion(0.287470930f, -0.132824744f, 0.244619591f, 0.916449294f), SpineRotation = new quaternion(0.542923375f, -0.150848642f, 0.276579739f, 0.778448806f), ChestRotation = new quaternion(0.583151580f, -0.189817622f, 0.315609541f, 0.724081572f), Pitch = math.radians(63.681915893f), Pelvis = math.radians(24.298210361f), RightFootRotation = new quaternion(0.117627854302f, 0.0305150811883f, -0.038523506143f, 0.991840943492f), LeftFootRotation = new quaternion(0.172143051322f, -0.331564941947f, 0.112724785438f, 0.920719600042f), RightClavicleMotion = new quaternion(-0.0137003657498f, -0.279200122568f, 0.00737219343002f, 0.960106891081f), LeftClavicleMotion = new quaternion(0.00725244429338f, 0.156259921723f, 0.0479960286489f, 0.986522488415f), RightAnkle = new float3(0.453281484674f, 1.16469934113f, 0.00201460275716f), LeftAnkle = new float3(0.115798196669f, 0.452689915072f, -0.196833603852f) }; // source frame 735
                case 6: return new SourceKey { T = 0.571428571f, Hips = new float3(0.388652261f, 1.815285371f, 0.024521999f), RightSole = new float3(0.481296361f, 1.030283305f, 0.063050849f), LeftSole = new float3(0.241616881f, 0.967759588f, -0.132220859f), RightKnee = new float3(0.000089454f, -0.395757181f, 0.330513953f), LeftKnee = new float3(-0.307555717f, -0.396049003f, 0.120074541f), RightPalm = new float3(0.151271298f, 1.116271438f, 0.529759023f), LeftPalm = new float3(-0.225440727f, 1.195815399f, 0.081556117f), RightReach = new float3(0.011694411f, -0.654101085f, -0.079057101f), LeftReach = new float3(-0.018355992f, -0.729211640f, -0.079902639f), RightElbow = new float3(0.104953815f, -0.311300159f, 0.079442746f), LeftElbow = new float3(-0.162230393f, -0.233846098f, -0.182295211f), RightArmReach = new float3(0.018411272f, -0.596990110f, 0.060036750f), LeftArmReach = new float3(-0.188305694f, -0.528064940f, -0.229627070f), PelvisRotation = new quaternion(0.436183909f, -0.292605037f, 0.125746606f, 0.841613736f), SpineRotation = new quaternion(0.672568020f, -0.251051937f, 0.287584403f, 0.633971919f), ChestRotation = new quaternion(0.708733195f, -0.254883250f, 0.340726008f, 0.562705584f), Pitch = math.radians(86.529737024f), Pelvis = math.radians(41.541649594f), RightFootRotation = new quaternion(0.0799492944414f, -0.00460601009473f, -0.00241723245854f, 0.99678535903f), LeftFootRotation = new quaternion(0.186459931255f, -0.441104575031f, 0.00438747744403f, 0.877861149593f), RightClavicleMotion = new quaternion(-0.0534857592768f, -0.362022323083f, 0.0509411282805f, 0.929238458413f), LeftClavicleMotion = new quaternion(-0.0720638686457f, 0.305186816885f, -0.0805087165939f, 0.946142775794f), RightAnkle = new float3(0.475437834757f, 1.15264031452f, 0.00266780559159f), LeftAnkle = new float3(0.29520510755f, 1.0946177023f, -0.112583548159f) }; // source frame 780
                case 7: return new SourceKey { T = 0.678571429f, Hips = new float3(0.271260329f, 1.890362383f, -0.027190060f), RightSole = new float3(0.477582913f, 1.018645219f, 0.060433971f), LeftSole = new float3(-0.016422895f, 1.019894241f, 0.207711271f), RightKnee = new float3(0.080111291f, -0.392044697f, 0.325186661f), LeftKnee = new float3(-0.263514256f, -0.314120569f, 0.312652734f), RightPalm = new float3(0.147930461f, 1.142663441f, 0.541374990f), LeftPalm = new float3(-0.330627310f, 1.447306216f, 0.121517699f), RightReach = new float3(0.105615035f, -0.733102040f, -0.017820837f), LeftReach = new float3(-0.160964568f, -0.776373141f, 0.210521361f), RightElbow = new float3(0.061874649f, -0.325343572f, 0.067508003f), LeftElbow = new float3(-0.226729220f, -0.129365917f, -0.214691785f), RightArmReach = new float3(0.018277945f, -0.621089710f, 0.078393866f), LeftArmReach = new float3(-0.271358437f, -0.425025974f, -0.205842122f), PelvisRotation = new quaternion(0.430887883f, -0.209095933f, -0.020874198f, 0.877598308f), SpineRotation = new quaternion(0.725999313f, -0.253472915f, 0.061874886f, 0.636276652f), ChestRotation = new quaternion(0.776708415f, -0.283380331f, 0.102434298f, 0.553106536f), Pitch = math.radians(86.678909232f), Pelvis = math.radians(44.124111705f), RightFootRotation = new quaternion(0.0214449096996f, 0.0166971214343f, 0.027070968315f, 0.99926397146f), LeftFootRotation = new quaternion(0.0225953546353f, -0.125674805931f, 0.0109234036058f, 0.99175398782f), RightClavicleMotion = new quaternion(-0.0800623254951f, -0.324188911495f, 0.10212984211f, 0.937049128408f), LeftClavicleMotion = new quaternion(-0.0271830587803f, 0.265987714205f, -0.00933851104742f, 0.963547824147f), RightAnkle = new float3(0.462061168141f, 1.13245173041f, -0.011667738209f), LeftAnkle = new float3(0.0251099558761f, 1.13879785523f, 0.149988142443f) }; // source frame 825
                case 8: return new SourceKey { T = 0.821428571f, Hips = new float3(0.120472415f, 2.058832484f, 0.029971226f), RightSole = new float3(0.330312482f, 1.044090241f, 0.228713990f), LeftSole = new float3(-0.023453333f, 1.016305368f, 0.207076689f), RightKnee = new float3(0.095334778f, -0.445308543f, 0.241815650f), LeftKnee = new float3(-0.091772754f, -0.452908025f, 0.228725402f), RightPalm = new float3(0.398565686f, 1.757294968f, 0.462746110f), LeftPalm = new float3(-0.253816898f, 1.769204948f, 0.148226634f), RightReach = new float3(0.130012843f, -0.907511105f, 0.101135449f), LeftReach = new float3(-0.010766398f, -0.921583234f, 0.137039992f), RightElbow = new float3(0.249883610f, -0.221953924f, -0.050287962f), LeftElbow = new float3(-0.144107212f, -0.194809651f, -0.235619510f), RightArmReach = new float3(0.263281912f, -0.519245377f, -0.019903248f), LeftArmReach = new float3(-0.124213179f, -0.492892891f, -0.220271461f), PelvisRotation = new quaternion(0.261883615f, -0.071293846f, 0.054899314f, 0.960895533f), SpineRotation = new quaternion(0.487974015f, -0.098547535f, 0.112643710f, 0.859930892f), ChestRotation = new quaternion(0.541943238f, -0.107901083f, 0.126003069f, 0.823879912f), Pitch = math.radians(53.345022606f), Pelvis = math.radians(22.470392757f), RightFootRotation = new quaternion(-0.00583227458704f, -0.0247762134459f, -0.0737146485885f, 0.996954499666f), LeftFootRotation = new quaternion(0.0190017029561f, -0.120250699657f, 0.0111041723808f, 0.992499572732f), RightClavicleMotion = new quaternion(0.0333933269927f, -0.225608392076f, -0.0719588262997f, 0.970982835304f), LeftClavicleMotion = new quaternion(0.0525386608318f, 0.189994303786f, 0.154001391157f, 0.968207325509f), RightAnkle = new float3(0.343548306141f, 1.15386793655f, 0.148901023338f), LeftAnkle = new float3(0.0166429689012f, 1.13470269296f, 0.149216870342f) }; // source frame 885
                case 9: return new SourceKey { T = 1.000000000f, Hips = new float3(0.195060108f, 2.117161462f, 0.238409745f), RightSole = new float3(0.330403183f, 1.012615120f, 0.256336568f), LeftSole = new float3(-0.041272026f, 1.020910673f, 0.247728045f), RightKnee = new float3(0.028135374f, -0.514429940f, 0.020819823f), LeftKnee = new float3(-0.082196365f, -0.507141277f, 0.043757399f), RightPalm = new float3(0.547105699f, 2.035304467f, 0.379937191f), LeftPalm = new float3(-0.167431978f, 2.023704893f, 0.299205263f), RightReach = new float3(0.040339108f, -0.991467768f, -0.062310646f), LeftReach = new float3(-0.119089862f, -0.979543859f, -0.056738203f), RightElbow = new float3(0.173896376f, -0.279936406f, -0.075032668f), LeftElbow = new float3(-0.147845619f, -0.274149420f, -0.131217417f), RightArmReach = new float3(0.200028394f, -0.553574893f, 0.042967541f), LeftArmReach = new float3(-0.204127881f, -0.540291266f, -0.006775552f), PelvisRotation = new quaternion(0.035395001f, -0.012122512f, 0.016989673f, 0.999155438f), SpineRotation = new quaternion(0.076148114f, -0.014935096f, 0.023587694f, 0.996705588f), ChestRotation = new quaternion(0.115376999f, -0.015988125f, 0.029022315f, 0.992768973f), Pitch = math.radians(7.240796344f), Pelvis = math.radians(-3.689142187f), RightFootRotation = new quaternion(0.0161615671567f, -0.0442177081369f, 0.000819184370428f, 0.998890848377f), LeftFootRotation = new quaternion(0.00235446340605f, 0.0157730383458f, 0.0119924911344f, 0.99980090414f), RightClavicleMotion = new quaternion(0.0652034575346f, -0.073184458404f, -0.17425535536f, 0.979809989387f), LeftClavicleMotion = new quaternion(0.0676084083796f, 0.0514488691996f, 0.244997692568f, 0.965794102079f), RightAnkle = new float3(0.329988554065f, 1.12626839718f, 0.182130823512f), LeftAnkle = new float3(-0.018619091199f, 1.13704289996f, 0.175639816789f) }; // source frame 960
                default: return Key(9);
            }
        }
        private static SourceKey HighKey(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.000000000f, Hips = new float3(-0.017103902f, 1.045171498f, -1.618875629f), RightSole = new float3(0.093642513f, 0.037517401f, -2.029236083f), RightKnee = new float3(0.010890153f, -0.495429752f, -0.142456984f), RightReach = new float3(0.015566744f, -0.874595651f, -0.443847174f), RightPalm = new float3(0.311064227f, 1.023985625f, -1.432958955f), RightElbow = new float3(0.199745507f, -0.250889253f, -0.106726555f), RightArmReach = new float3(0.181549804f, -0.501384310f, 0.055772969f), LeftSole = new float3(-0.141249880f, 0.014564700f, -1.210672713f), LeftKnee = new float3(-0.021201280f, -0.440955996f, 0.266404848f), LeftReach = new float3(-0.026661626f, -0.922346827f, 0.319862751f), LeftPalm = new float3(-0.355183492f, 0.973586446f, -1.603672360f), LeftElbow = new float3(-0.124938739f, -0.242661407f, -0.199348928f), LeftArmReach = new float3(-0.164034306f, -0.510594835f, -0.072194818f), PelvisRotation = new quaternion(0.088715447f, 0.032185569f, 0.012139670f, 0.995462851f), SpineRotation = new quaternion(0.125346241f, 0.013086827f, 0.038413363f, 0.991282739f), ChestRotation = new quaternion(0.156220296f, 0.006418966f, 0.040136261f, 0.986885554f), Pitch = math.radians(11.739704198f), Pelvis = math.radians(0.666162449f), RightFootRotation = new quaternion(0.191840513567f, -0.0445627932173f, -0.0271797988675f, 0.98003705713f), LeftFootRotation = new quaternion(-0.0808770433708f, 0.127454462126f, 0.045377185823f, 0.987499455669f), RightClavicleMotion = new quaternion(0.0422202829582f, -0.0611250972492f, -0.116960402879f, 0.990354196412f), LeftClavicleMotion = new quaternion(0.0446070320552f, -0.00354341450078f, 0.205177589907f, 0.97770129053f), RightAnkle = new float3(0.0931800797593f, 0.171315143391f, -2.06618011764f), LeftAnkle = new float3(-0.138482766037f, 0.122085374775f, -1.29555556391f) }; // I15 frame 676
                case 1: return new SourceKey { T = 0.256465517f, Hips = new float3(0.016136386f, 0.959318360f, -0.558322477f), RightSole = new float3(0.196259239f, 0.008634927f, -0.567625139f), RightKnee = new float3(0.106774935f, -0.444807069f, 0.237926484f), RightReach = new float3(0.070998530f, -0.832230641f, -0.050600326f), RightPalm = new float3(0.501027869f, 1.482565230f, 0.017472762f), RightElbow = new float3(0.335876325f, 0.004137390f, 0.037472903f), RightArmReach = new float3(0.237463851f, 0.010971834f, 0.319879044f), LeftSole = new float3(-0.096688457f, 0.011424568f, -0.533394991f), LeftKnee = new float3(0.095936343f, -0.458095885f, 0.216350655f), LeftReach = new float3(-0.029466912f, -0.831976994f, -0.064917251f), LeftPalm = new float3(-0.278765422f, 1.489459654f, -0.024114090f), LeftElbow = new float3(-0.337867206f, -0.002089251f, -0.008696451f), LeftArmReach = new float3(-0.194946237f, 0.022544930f, 0.252936320f), PelvisRotation = new quaternion(0.135280644f, 0.138734637f, -0.022796048f, 0.980781417f), SpineRotation = new quaternion(0.252298074f, 0.112743488f, -0.040010821f, 0.960225870f), ChestRotation = new quaternion(0.218508073f, 0.105649749f, -0.024641959f, 0.969786124f), Pitch = math.radians(22.284688738f), Pelvis = math.radians(5.567158655f), RightFootRotation = new quaternion(0.0333754255409f, 0.0376496012884f, 0.00318124655542f, 0.998728425631f), LeftFootRotation = new quaternion(0.00911229527315f, 0.306476644648f, -0.00375849155414f, 0.951827140872f), RightClavicleMotion = new quaternion(-0.0619519582103f, -0.139443514864f, 0.146424059211f, 0.977382962774f), LeftClavicleMotion = new quaternion(-0.022545419069f, 0.0466278706829f, -0.0817337909364f, 0.995307557077f), RightAnkle = new float3(0.178715542555f, 0.124088355959f, -0.633168370017f), LeftAnkle = new float3(-0.104911151556f, 0.130340729895f, -0.598994161704f) }; // I15 frame 795
                case 2: return new SourceKey { T = 0.321120690f, Hips = new float3(0.035953782f, 1.529218606f, -0.331945991f), RightSole = new float3(0.147649285f, 0.450306010f, -0.461397455f), RightKnee = new float3(0.106048759f, -0.502381250f, 0.047222530f), RightReach = new float3(0.042627948f, -0.954950921f, -0.113348916f), RightPalm = new float3(0.506464639f, 1.484238642f, 0.030391398f), RightElbow = new float3(0.268254410f, -0.116176124f, -0.169637620f), RightArmReach = new float3(0.237899049f, -0.381830788f, -0.035506697f), LeftSole = new float3(-0.017494189f, 0.438864775f, -0.372842796f), LeftKnee = new float3(0.075888235f, -0.500685926f, 0.097045385f), LeftReach = new float3(0.034185930f, -0.945783899f, -0.089430908f), LeftPalm = new float3(-0.266522681f, 1.502047217f, -0.014688189f), LeftElbow = new float3(-0.254001153f, -0.076834807f, -0.209318105f), LeftArmReach = new float3(-0.187349018f, -0.332802636f, -0.069593675f), PelvisRotation = new quaternion(0.274882442f, 0.172772609f, 0.011684485f, 0.945755117f), SpineRotation = new quaternion(0.439616916f, 0.132957428f, 0.000502521f, 0.888289951f), ChestRotation = new quaternion(0.477190045f, 0.104201671f, 0.030839801f, 0.872055376f), Pitch = math.radians(46.461381893f), Pelvis = math.radians(22.323227342f), RightFootRotation = new quaternion(0.244886411792f, 0.209755442947f, -0.199585473352f, 0.925310184911f), LeftFootRotation = new quaternion(0.192435056765f, 0.254212877408f, 0.0469374092019f, 0.946647474779f), RightClavicleMotion = new quaternion(-0.0217693165674f, -0.140585252701f, 0.0485491070888f, 0.988637885062f), LeftClavicleMotion = new quaternion(0.0131344840093f, 0.0263798964542f, 0.0626557287959f, 0.997600043124f), RightAnkle = new float3(0.168426209033f, 0.582554747555f, -0.474331931525f), LeftAnkle = new float3(-0.0197047678278f, 0.57514764492f, -0.392339874533f) }; // I15 frame 825
                case 3: return new SourceKey { T = 0.385775862f, Hips = new float3(-0.014479376f, 1.838356627f, -0.229923104f), RightSole = new float3(0.362971113f, 1.460026245f, -0.282964474f), RightKnee = new float3(0.468527115f, 0.061274513f, 0.206375879f), RightReach = new float3(0.235208214f, -0.293889457f, -0.026101087f), RightPalm = new float3(0.408419479f, 1.514681565f, 0.028207602f), RightElbow = new float3(0.191632986f, -0.250030738f, -0.122456813f), RightArmReach = new float3(0.231775467f, -0.540058483f, -0.183754782f), LeftSole = new float3(-0.073675686f, 0.681344391f, -0.206994302f), LeftKnee = new float3(0.046255556f, -0.512714054f, 0.029119581f), LeftReach = new float3(0.044616542f, -0.990548335f, -0.050230332f), LeftPalm = new float3(-0.278216733f, 1.503989166f, -0.001869391f), LeftElbow = new float3(-0.205083125f, -0.214507122f, -0.161746249f), LeftArmReach = new float3(-0.185368649f, -0.510425640f, -0.200842575f), PelvisRotation = new quaternion(0.313832775f, 0.257155665f, 0.135350128f, 0.903913877f), SpineRotation = new quaternion(0.506693892f, 0.211352460f, 0.045286569f, 0.834590057f), ChestRotation = new quaternion(0.553423712f, 0.172263758f, 0.060091221f, 0.812672405f), Pitch = math.radians(55.742709075f), Pelvis = math.radians(31.024892342f), RightFootRotation = new quaternion(0.112173191987f, 0.466916200409f, 0.0171443437758f, 0.876990597596f), LeftFootRotation = new quaternion(0.168076332117f, 0.320068766762f, -0.0957979197383f, 0.927431447439f), RightClavicleMotion = new quaternion(-0.019545061343f, -0.34023985917f, 0.0119465008966f, 0.940059631047f), LeftClavicleMotion = new quaternion(0.0360893621944f, 0.17532100159f, 0.121427115621f, 0.97632758843f), RightAnkle = new float3(0.301105487591f, 1.58031639541f, -0.291213420927f), LeftAnkle = new float3(-0.0502394844659f, 0.811959067034f, -0.244964207423f) }; // I15 frame 855
                case 4: return new SourceKey { T = 0.450431034f, Hips = new float3(0.094605265f, 1.930848926f, -0.178589156f), RightSole = new float3(0.435439095f, 1.450270883f, -0.022482232f), RightKnee = new float3(0.295275727f, -0.054572869f, 0.419162587f), RightReach = new float3(0.227165636f, -0.401723261f, 0.088296578f), RightPalm = new float3(0.141037508f, 1.511758527f, 0.300695662f), RightElbow = new float3(0.126826229f, -0.289047170f, -0.120834943f), RightArmReach = new float3(0.006231733f, -0.539189955f, -0.009612159f), LeftSole = new float3(0.092718060f, 0.799733747f, -0.203496127f), LeftKnee = new float3(0.040435084f, -0.514009157f, 0.004776792f), LeftReach = new float3(0.081569969f, -0.983044957f, -0.108968693f), LeftPalm = new float3(-0.280734479f, 1.504049421f, -0.009603742f), LeftElbow = new float3(-0.169885438f, -0.214928629f, -0.197936517f), LeftArmReach = new float3(-0.168097697f, -0.511167365f, -0.239462025f), PelvisRotation = new quaternion(0.333972184f, 0.080977568f, 0.185944179f, 0.920505283f), SpineRotation = new quaternion(0.576527334f, 0.067594929f, 0.150498123f, 0.800248382f), ChestRotation = new quaternion(0.625753257f, 0.041627990f, 0.163934296f, 0.761462749f), Pitch = math.radians(66.342135514f), Pelvis = math.radians(32.394913092f), RightFootRotation = new quaternion(0.0123390534586f, 0.132993805117f, -0.0264487588821f, 0.990687063968f), LeftFootRotation = new quaternion(-0.0458193101526f, 0.132093716815f, 0.0821568985629f, 0.986763439135f), RightClavicleMotion = new quaternion(-0.00706260808084f, -0.342430455682f, -0.00609296371519f, 0.939496875131f), LeftClavicleMotion = new quaternion(0.0267851596464f, 0.207643349421f, 0.0975807097567f, 0.972956730665f), RightAnkle = new float3(0.409929183818f, 1.56391431259f, -0.0916047802166f), LeftAnkle = new float3(0.0880169504804f, 0.913015321918f, -0.286245646471f) }; // I15 frame 885
                case 5: return new SourceKey { T = 0.515086207f, Hips = new float3(0.229679385f, 2.074886470f, -0.137019333f), RightSole = new float3(0.440923475f, 1.449771964f, -0.017744611f), RightKnee = new float3(0.164542527f, -0.253159374f, 0.417970472f), RightReach = new float3(0.084077788f, -0.534552949f, 0.032007032f), RightPalm = new float3(0.136653456f, 1.490553266f, 0.329654448f), RightElbow = new float3(0.140091947f, -0.294788233f, -0.087797416f), RightArmReach = new float3(-0.017838142f, -0.544571793f, -0.041416248f), LeftSole = new float3(0.138654953f, 0.950652413f, -0.249077734f), LeftKnee = new float3(-0.061225150f, -0.511250719f, 0.027155301f), LeftReach = new float3(-0.017094980f, -0.969227243f, -0.124286857f), LeftPalm = new float3(-0.275054121f, 1.509920984f, -0.007940095f), LeftElbow = new float3(-0.177194852f, -0.207015962f, -0.199951540f), LeftArmReach = new float3(-0.201968373f, -0.499339979f, -0.258414305f), PelvisRotation = new quaternion(0.451016439f, -0.060412951f, 0.190455871f, 0.869862638f), SpineRotation = new quaternion(0.679144238f, -0.053656456f, 0.234931950f, 0.693318879f), ChestRotation = new quaternion(0.709780652f, -0.075916496f, 0.257631311f, 0.651209812f), Pitch = math.radians(83.882779225f), Pelvis = math.radians(45.343246228f), RightFootRotation = new quaternion(0.0300792598094f, 0.156897647622f, 0.0254289034753f, 0.986829132711f), LeftFootRotation = new quaternion(0.0884896948423f, -0.107476186465f, 0.225418470638f, 0.964263945372f), RightClavicleMotion = new quaternion(-0.0175278459629f, -0.338202462172f, 0.0093484765322f, 0.940863685761f), LeftClavicleMotion = new quaternion(-0.0189415592882f, 0.244937131795f, 0.00226699250731f, 0.969351267366f), RightAnkle = new float3(0.401736465182f, 1.56348897599f, -0.0784167410776f), LeftAnkle = new float3(0.124605112958f, 1.08250377285f, -0.287901750583f) }; // I15 frame 915
                case 6: return new SourceKey { T = 0.579741379f, Hips = new float3(0.273873734f, 2.217166916f, -0.117635652f), RightSole = new float3(0.464153159f, 1.449145350f, -0.017982606f), RightKnee = new float3(0.141812216f, -0.336823401f, 0.363734133f), RightReach = new float3(0.058192606f, -0.661220492f, 0.013878472f), RightPalm = new float3(0.183711261f, 1.565255782f, 0.382421778f), RightElbow = new float3(0.083912495f, -0.327219226f, 0.010977869f), RightArmReach = new float3(-0.017704621f, -0.607765061f, -0.010304738f), LeftSole = new float3(0.227976392f, 1.593594829f, -0.166998666f), LeftKnee = new float3(-0.205987996f, -0.308194040f, 0.358397275f), LeftReach = new float3(0.070634647f, -0.486440130f, 0.002963820f), LeftPalm = new float3(-0.222033946f, 1.622989981f, 0.079922697f), LeftElbow = new float3(-0.188348943f, -0.243142513f, -0.140145054f), LeftArmReach = new float3(-0.208082625f, -0.531724127f, -0.216408983f), PelvisRotation = new quaternion(0.434716444f, -0.092024711f, 0.092969220f, 0.891016156f), SpineRotation = new quaternion(0.685366252f, -0.094104970f, 0.197050252f, 0.694685939f), ChestRotation = new quaternion(0.718192203f, -0.108101908f, 0.225136065f, 0.649482632f), Pitch = math.radians(82.248690981f), Pelvis = math.radians(41.842802422f), RightFootRotation = new quaternion(0.0173863035592f, 0.160526589827f, 0.0291630152241f, 0.986447387827f), LeftFootRotation = new quaternion(0.303967525718f, -0.167815551328f, 0.0511975192074f, 0.93638693822f), RightClavicleMotion = new quaternion(-0.0391298174396f, -0.348910791472f, 0.0382895524426f, 0.9355554645f), LeftClavicleMotion = new quaternion(-0.0626308580422f, 0.313997613825f, -0.0608383588321f, 0.945400215902f), RightAnkle = new float3(0.423726635498f, 1.5608974876f, -0.0801408341074f), LeftAnkle = new float3(0.252848084002f, 1.72577572397f, -0.138288178431f) }; // I15 frame 945
                case 7: return new SourceKey { T = 0.644396552f, Hips = new float3(0.192035231f, 2.218812806f, -0.067547241f), RightSole = new float3(0.456719381f, 1.451768416f, -0.018719700f), RightKnee = new float3(0.192002008f, -0.338901147f, 0.337852732f), RightReach = new float3(0.126675249f, -0.652064172f, -0.025858733f), RightPalm = new float3(0.206206141f, 1.665559184f, 0.508467263f), RightElbow = new float3(0.104641327f, -0.318845941f, 0.040270349f), RightArmReach = new float3(0.051781484f, -0.612005216f, 0.067627781f), LeftSole = new float3(-0.004584355f, 1.446750471f, 0.195236960f), LeftKnee = new float3(-0.195432741f, -0.232304312f, 0.416778092f), LeftReach = new float3(-0.061076478f, -0.656441143f, 0.225255147f), LeftPalm = new float3(-0.262486694f, 1.692809533f, 0.309920003f), LeftElbow = new float3(-0.193755459f, -0.267801659f, -0.070536058f), LeftArmReach = new float3(-0.195507539f, -0.566442640f, -0.053347456f), PelvisRotation = new quaternion(0.341866295f, -0.081519409f, 0.034103350f, 0.935584835f), SpineRotation = new quaternion(0.619839084f, -0.094494066f, 0.149731908f, 0.764493778f), ChestRotation = new quaternion(0.654196798f, -0.107477952f, 0.178234068f, 0.727122862f), Pitch = math.radians(69.784917517f), Pelvis = math.radians(30.424190476f), RightFootRotation = new quaternion(0.0329970897778f, 0.173332974081f, 0.0446751936976f, 0.9832959876f), LeftFootRotation = new quaternion(-0.0147091190689f, -0.133609026141f, 0.0223912999724f, 0.990671943499f), RightClavicleMotion = new quaternion(-0.031423281132f, -0.336208760368f, 0.0297613075066f, 0.940792491164f), LeftClavicleMotion = new quaternion(-0.0628874044468f, 0.331240295729f, -0.054702276984f, 0.93985780932f), RightAnkle = new float3(0.411800692732f, 1.56449224851f, -0.0757148537357f), LeftAnkle = new float3(0.03786854005f, 1.56462804697f, 0.140016786063f) }; // I15 frame 975
                case 8: return new SourceKey { T = 0.773706897f, Hips = new float3(0.152433803f, 2.462593458f, 0.064168376f), RightSole = new float3(0.310414660f, 1.449134330f, 0.304216050f), RightKnee = new float3(0.087673165f, -0.431608771f, 0.268124061f), RightReach = new float3(0.063460931f, -0.903000361f, 0.159365464f), RightPalm = new float3(0.519434576f, 2.229555923f, 0.442882736f), RightElbow = new float3(0.247135942f, -0.209679090f, -0.095878817f), RightArmReach = new float3(0.278556017f, -0.500271480f, -0.032209400f), LeftSole = new float3(-0.009349108f, 1.450177921f, 0.194354829f), LeftKnee = new float3(-0.093356445f, -0.440953747f, 0.250414844f), LeftReach = new float3(-0.018739984f, -0.891179029f, 0.088074846f), LeftPalm = new float3(-0.239366125f, 2.165521110f, 0.296098362f), LeftElbow = new float3(-0.195677898f, -0.225051921f, -0.159047274f), LeftArmReach = new float3(-0.195875407f, -0.523158833f, -0.134204104f), PelvisRotation = new quaternion(0.257291448f, -0.014950460f, 0.036562195f, 0.965526178f), SpineRotation = new quaternion(0.462467424f, -0.006765405f, 0.090267767f, 0.882003311f), ChestRotation = new quaternion(0.513488381f, -0.004300232f, 0.102858663f, 0.851898636f), Pitch = math.radians(49.725257123f), Pelvis = math.radians(20.328077253f), RightFootRotation = new quaternion(0.0167340011388f, -0.0395947336284f, -0.0266046219688f, 0.998721394767f), LeftFootRotation = new quaternion(0.00708596436967f, -0.137096632755f, -0.00725401471278f, 0.990505770638f), RightClavicleMotion = new quaternion(0.0348031736321f, -0.208404969494f, -0.0716635037701f, 0.974792516396f), LeftClavicleMotion = new quaternion(0.0279143088317f, 0.197527197865f, 0.100541878824f, 0.974728232929f), RightAnkle = new float3(0.310428714397f, 1.56277086361f, 0.229623433832f), LeftAnkle = new float3(0.0391598393963f, 1.56823666134f, 0.146153627918f) }; // I15 frame 1035
                case 9: return new SourceKey { T = 1.000000000f, Hips = new float3(0.146384048f, 2.549858946f, 0.315778122f), RightSole = new float3(0.313885489f, 1.445271525f, 0.302652950f), RightKnee = new float3(0.039262007f, -0.513718735f, -0.020366231f), RightReach = new float3(0.069387129f, -0.992128901f, -0.089942708f), RightPalm = new float3(0.488789664f, 2.465587584f, 0.462446472f), RightElbow = new float3(0.152438205f, -0.300451892f, -0.026935045f), RightArmReach = new float3(0.173572832f, -0.563953385f, 0.113083682f), LeftSole = new float3(-0.078969835f, 1.447392857f, 0.304083640f), LeftKnee = new float3(-0.063083239f, -0.511745549f, -0.000474604f), LeftReach = new float3(-0.103069433f, -0.988006582f, -0.079222486f), LeftPalm = new float3(-0.199754013f, 2.472358958f, 0.413697620f), LeftElbow = new float3(-0.157233882f, -0.289269108f, -0.076388033f), LeftArmReach = new float3(-0.202056358f, -0.540917297f, 0.079011735f), PelvisRotation = new quaternion(0.019202258f, 0.002707222f, 0.005530931f, 0.999796656f), SpineRotation = new quaternion(0.018942570f, 0.009039191f, 0.002573987f, 0.999776398f), ChestRotation = new quaternion(0.028218869f, 0.011241080f, 0.003492079f, 0.999532460f), Pitch = math.radians(-0.319202175f), Pelvis = math.radians(-7.296377308f), RightFootRotation = new quaternion(0.00528311193531f, -0.0451364547753f, -0.0069327551074f, 0.998942804211f), LeftFootRotation = new quaternion(-0.0251831170667f, 0.0218541486783f, 0.00823816184863f, 0.999409995692f), RightClavicleMotion = new quaternion(0.0558496638972f, -0.0746789190253f, -0.147082407545f, 0.984718558516f), LeftClavicleMotion = new quaternion(0.0516295496295f, 0.0490794650113f, 0.200785452156f, 0.977041860885f), RightAnkle = new float3(0.310526622516f, 1.55704920229f, 0.228025547557f), LeftAnkle = new float3(-0.0514408306436f, 1.5625332077f, 0.234365503594f) }; // I15 frame 1140
                default: return HighKey(9);
            }
        }
        private const int HighBoundaryCount = 10;
        private static SourceKey HighBoundary(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.159482759f, Hips = new float3(0.000000000f, 1.019182019f, -0.971885494f), RightSole = new float3(0.108620161f, 0.006579584f, -0.849638427f), RightKnee = new float3(0.027982207f, -0.455852159f, 0.239330384f), RightReach = new float3(0.007577660f, -0.902996337f, 0.054207631f), RightPalm = new float3(0.321240620f, 1.395528351f, -0.429109265f), RightElbow = new float3(0.284145628f, -0.159337155f, 0.090039854f), RightArmReach = new float3(0.173884370f, -0.130072240f, 0.366573709f), LeftSole = new float3(-0.142272861f, 0.033453518f, -1.210139095f), LeftKnee = new float3(-0.039401291f, -0.510362283f, 0.061976650f), LeftReach = new float3(-0.041456982f, -0.848455815f, -0.284885330f), LeftPalm = new float3(-0.220653688f, 1.413341291f, -0.309310593f), LeftElbow = new float3(-0.231430781f, -0.164933267f, 0.182950959f), LeftArmReach = new float3(-0.073899323f, -0.091899922f, 0.426538567f), PelvisRotation = new quaternion(0.098345035f, 0.036824663f, 0.025245147f, 0.994150331f), SpineRotation = new quaternion(0.151054045f, 0.074752460f, 0.041008589f, 0.984841632f), ChestRotation = new quaternion(0.131611919f, 0.086403302f, 0.043714503f, 0.986560598f), Pitch = math.radians(13.128531776f), Pelvis = math.radians(1.829125283f), RightFootRotation = new quaternion(0.0140290856382f, -0.0376919511908f, 0.00150167002354f, 0.999189795063f), LeftFootRotation = new quaternion(0.120811167146f, 0.113450927653f, 0.0626140706679f, 0.98418139947f), RightClavicleMotion = new quaternion(0.0127960769178f, -0.181469482364f, -0.0304667907119f, 0.982841219145f), LeftClavicleMotion = new quaternion(-0.0161180393704f, 0.233828325559f, 0.00580265455457f, 0.972126973277f), RightAnkle = new float3(0.102214284465f, 0.119494017565f, -0.921778943824f), LeftAnkle = new float3(-0.13609360652f, 0.167417867067f, -1.2526697427f) }; // I15 frame 750
                case 1: return new SourceKey { T = 0.224137931f, Hips = new float3(0.018360561f, 1.106225090f, -0.712646828f), RightSole = new float3(0.170479499f, 0.109387105f, -0.667752976f), RightKnee = new float3(0.090545252f, -0.440072977f, 0.252983319f), RightReach = new float3(0.057482566f, -0.865751737f, 0.024227669f), RightPalm = new float3(0.480161181f, 1.506979246f, -0.010536380f), RightElbow = new float3(0.298051245f, -0.054429669f, 0.149790215f), RightArmReach = new float3(0.266911854f, -0.099808100f, 0.443824379f), LeftSole = new float3(-0.109722789f, 0.089120998f, -0.631189545f), LeftKnee = new float3(0.021870643f, -0.456878427f, 0.238006314f), LeftReach = new float3(-0.039026602f, -0.886500915f, 0.022737323f), LeftPalm = new float3(-0.278556569f, 1.497424464f, -0.016057122f), LeftElbow = new float3(-0.290730579f, -0.116668166f, 0.126879911f), LeftArmReach = new float3(-0.188959349f, -0.084482009f, 0.406328692f), PelvisRotation = new quaternion(0.111456442f, 0.096383176f, -0.001892383f, 0.989082486f), SpineRotation = new quaternion(0.223408104f, 0.098087408f, -0.009590058f, 0.969729710f), ChestRotation = new quaternion(0.210687667f, 0.094610733f, 0.021963501f, 0.972716362f), Pitch = math.radians(20.024386990f), Pelvis = math.radians(3.161631673f), RightFootRotation = new quaternion(0.163583708293f, 0.0418774211381f, -0.0634917812649f, 0.983593130157f), LeftFootRotation = new quaternion(0.106170689918f, 0.225001472378f, 0.0482826772802f, 0.967352523698f), RightClavicleMotion = new quaternion(-0.0434797080977f, -0.223466093918f, 0.0753459825255f, 0.970822024251f), LeftClavicleMotion = new quaternion(-0.0345196071291f, 0.191305147157f, -0.0496193085468f, 0.979667628134f), RightAnkle = new float3(0.169293189624f, 0.239953561533f, -0.704251734165f), LeftAnkle = new float3(-0.114116103285f, 0.220243966016f, -0.674076931256f) }; // I15 frame 780
                case 2: return new SourceKey { T = 0.280172414f, Hips = new float3(0.045484370f, 1.095838195f, -0.425884003f), RightSole = new float3(0.193284877f, 0.029402289f, -0.565054162f), RightKnee = new float3(0.053110295f, -0.509107249f, 0.062067164f), RightReach = new float3(0.047351765f, -0.938578649f, -0.161865531f), RightPalm = new float3(0.507531439f, 1.477738300f, 0.006890572f), RightElbow = new float3(0.315650269f, -0.073458721f, -0.095932092f), RightArmReach = new float3(0.231936634f, -0.123629861f, 0.186839613f), LeftSole = new float3(-0.095854629f, 0.035209326f, -0.528705071f), LeftKnee = new float3(0.026271858f, -0.510356848f, 0.068621459f), LeftReach = new float3(-0.060661653f, -0.924573572f, -0.166945443f), LeftPalm = new float3(-0.276658971f, 1.492646186f, -0.034297708f), LeftElbow = new float3(-0.297089190f, -0.037029565f, -0.156847272f), LeftArmReach = new float3(-0.186240620f, -0.100940924f, 0.113546673f), PelvisRotation = new quaternion(0.144820451f, 0.137059023f, 0.002658150f, 0.979915708f), SpineRotation = new quaternion(0.262858257f, 0.128197510f, -0.007558362f, 0.956249866f), ChestRotation = new quaternion(0.265520118f, 0.127094167f, -0.010408571f, 0.955634764f), Pitch = math.radians(24.762240441f), Pelvis = math.radians(7.063679335f), RightFootRotation = new quaternion(0.145159697582f, 0.03691933743f, -0.0357611575705f, 0.988072246514f), LeftFootRotation = new quaternion(0.132381658969f, 0.297516881631f, 0.043829361029f, 0.944477521503f), RightClavicleMotion = new quaternion(-0.0451556224123f, -0.0834789826518f, 0.127134017847f, 0.987334376352f), LeftClavicleMotion = new quaternion(-0.00894235530487f, -0.038113160921f, -0.0700989738275f, 0.996771566165f), RightAnkle = new float3(0.184688865912f, 0.159170065137f, -0.611057909569f), LeftAnkle = new float3(-0.107030014603f, 0.169354102755f, -0.569521070976f) }; // I15 frame 806
                case 3: return new SourceKey { T = 0.284482759f, Hips = new float3(0.051878871f, 1.145014694f, -0.405744103f), RightSole = new float3(0.193068013f, 0.047263263f, -0.560730391f), RightKnee = new float3(0.041344202f, -0.513723146f, 0.015569635f), RightReach = new float3(0.043552831f, -0.965111604f, -0.160124069f), RightPalm = new float3(0.506048191f, 1.476956866f, 0.001832049f), RightElbow = new float3(0.301555465f, -0.086129087f, -0.126017159f), RightArmReach = new float3(0.230605880f, -0.168365292f, 0.152709080f), LeftSole = new float3(-0.094249546f, 0.050692162f, -0.522360959f), LeftKnee = new float3(0.009359659f, -0.514328996f, 0.035232203f), LeftReach = new float3(-0.064024593f, -0.951576203f, -0.159842981f), LeftPalm = new float3(-0.275837781f, 1.495033689f, -0.034363320f), LeftElbow = new float3(-0.282710754f, -0.043567726f, -0.180029789f), LeftArmReach = new float3(-0.182616929f, -0.138355656f, 0.085453596f), PelvisRotation = new quaternion(0.157083214f, 0.134647439f, 0.006945232f, 0.978338742f), SpineRotation = new quaternion(0.273212925f, 0.128742947f, 0.002012299f, 0.953297384f), ChestRotation = new quaternion(0.284793214f, 0.127982020f, -0.000512210f, 0.950006929f), Pitch = math.radians(26.386627913f), Pelvis = math.radians(8.537175777f), RightFootRotation = new quaternion(0.216133060468f, 0.0493039082898f, -0.0499728899587f, 0.973836914f), LeftFootRotation = new quaternion(0.211860718146f, 0.29061281648f, 0.0626561681873f, 0.930985194078f), RightClavicleMotion = new quaternion(-0.0411070675236f, -0.0727118480733f, 0.119723697066f, 0.989287335667f), LeftClavicleMotion = new quaternion(-0.00692309450753f, -0.0521538443272f, -0.0673094791641f, 0.996344057692f), RightAnkle = new float3(0.187399941286f, 0.18280480127f, -0.58861191358f), LeftAnkle = new float3(-0.104113961149f, 0.190536780136f, -0.54284334253f) }; // I15 frame 808
                case 4: return new SourceKey { T = 0.375000000f, Hips = new float3(-0.021429922f, 1.812600686f, -0.233303850f), RightSole = new float3(0.306658176f, 1.326429743f, -0.326575954f), RightKnee = new float3(0.484554493f, -0.060692797f, 0.165488835f), RightReach = new float3(0.202544656f, -0.390102052f, -0.050346033f), RightPalm = new float3(0.446302542f, 1.511446545f, 0.031702420f), RightElbow = new float3(0.199689903f, -0.250859815f, -0.106899665f), RightArmReach = new float3(0.256192406f, -0.539673825f, -0.160554931f), LeftSole = new float3(-0.053199641f, 0.660416662f, -0.193735380f), LeftKnee = new float3(0.058398205f, -0.511443757f, 0.029633770f), LeftReach = new float3(0.063943302f, -0.989937515f, -0.045450660f), LeftPalm = new float3(-0.265459920f, 1.503591668f, -0.000433067f), LeftElbow = new float3(-0.209753492f, -0.213508913f, -0.157008468f), LeftArmReach = new float3(-0.183451847f, -0.510451433f, -0.181874435f), PelvisRotation = new quaternion(0.301161503f, 0.267493165f, 0.109945505f, 0.908658980f), SpineRotation = new quaternion(0.485667368f, 0.215506115f, 0.020697629f, 0.846909636f), ChestRotation = new quaternion(0.531945054f, 0.175963113f, 0.036549000f, 0.827487530f), Pitch = math.radians(52.596346968f), Pelvis = math.radians(28.692849073f), RightFootRotation = new quaternion(0.174638382789f, 0.48507132313f, -0.0290185686293f, 0.856367426639f), LeftFootRotation = new quaternion(0.145268453005f, 0.361002347298f, -0.0941953818863f, 0.916352340444f), RightClavicleMotion = new quaternion(-0.0208413846289f, -0.331374050335f, 0.015154795662f, 0.943147500458f), LeftClavicleMotion = new quaternion(0.0432243593139f, 0.174762687986f, 0.138481704419f, 0.973864710928f), RightAnkle = new float3(0.261578462663f, 1.4540481325f, -0.322560965296f), LeftAnkle = new float3(-0.0379503480566f, 0.791113673499f, -0.239843427233f) }; // I15 frame 850
                case 5: return new SourceKey { T = 0.385775862f, Hips = new float3(-0.014479376f, 1.838356627f, -0.229923104f), RightSole = new float3(0.362971113f, 1.460026245f, -0.282964474f), RightKnee = new float3(0.468527115f, 0.061274513f, 0.206375879f), RightReach = new float3(0.235208214f, -0.293889457f, -0.026101087f), RightPalm = new float3(0.408419479f, 1.514681565f, 0.028207602f), RightElbow = new float3(0.191632986f, -0.250030738f, -0.122456813f), RightArmReach = new float3(0.231775467f, -0.540058483f, -0.183754782f), LeftSole = new float3(-0.073675686f, 0.681344391f, -0.206994302f), LeftKnee = new float3(0.046255556f, -0.512714054f, 0.029119581f), LeftReach = new float3(0.044616542f, -0.990548335f, -0.050230332f), LeftPalm = new float3(-0.278216733f, 1.503989166f, -0.001869391f), LeftElbow = new float3(-0.205083125f, -0.214507122f, -0.161746249f), LeftArmReach = new float3(-0.185368649f, -0.510425640f, -0.200842575f), PelvisRotation = new quaternion(0.313832775f, 0.257155665f, 0.135350128f, 0.903913877f), SpineRotation = new quaternion(0.506693892f, 0.211352460f, 0.045286569f, 0.834590057f), ChestRotation = new quaternion(0.553423712f, 0.172263758f, 0.060091221f, 0.812672405f), Pitch = math.radians(55.742709075f), Pelvis = math.radians(31.024892342f), RightFootRotation = new quaternion(0.112173191987f, 0.466916200409f, 0.0171443437758f, 0.876990597596f), LeftFootRotation = new quaternion(0.168076332117f, 0.320068766762f, -0.0957979197383f, 0.927431447439f), RightClavicleMotion = new quaternion(-0.019545061343f, -0.34023985917f, 0.0119465008966f, 0.940059631047f), LeftClavicleMotion = new quaternion(0.0360893621944f, 0.17532100159f, 0.121427115621f, 0.97632758843f), RightAnkle = new float3(0.301105487591f, 1.58031639541f, -0.291213420927f), LeftAnkle = new float3(-0.0502394844659f, 0.811959067034f, -0.244964207423f) }; // I15 frame 855
                case 6: return new SourceKey { T = 0.482758621f, Hips = new float3(0.166201443f, 1.970606046f, -0.159094266f), RightSole = new float3(0.437804071f, 1.451034076f, -0.015336931f), RightKnee = new float3(0.231403715f, -0.135795032f, 0.440312681f), RightReach = new float3(0.146885528f, -0.433274636f, 0.067502733f), RightPalm = new float3(0.131890776f, 1.480037670f, 0.327432471f), RightElbow = new float3(0.144414121f, -0.286889631f, -0.105229005f), RightArmReach = new float3(0.003446610f, -0.538588386f, -0.026103469f), LeftSole = new float3(0.103551837f, 0.830321548f, -0.208895962f), LeftKnee = new float3(-0.004037721f, -0.515541143f, -0.008015865f), LeftReach = new float3(0.010186899f, -0.990676318f, -0.101122908f), LeftPalm = new float3(-0.277697667f, 1.503873292f, -0.007019738f), LeftElbow = new float3(-0.170434528f, -0.200151001f, -0.212428554f), LeftArmReach = new float3(-0.170916570f, -0.497499846f, -0.245114712f), PelvisRotation = new quaternion(0.399470744f, -0.002736580f, 0.185442752f, 0.897789854f), SpineRotation = new quaternion(0.621145021f, -0.025464842f, 0.183275527f, 0.761538237f), ChestRotation = new quaternion(0.659733903f, -0.055174093f, 0.200319345f, 0.722204373f), Pitch = math.radians(73.197727515f), Pelvis = math.radians(39.324320026f), RightFootRotation = new quaternion(0.0305630291525f, 0.156863701484f, 0.00932699657888f, 0.987103179785f), LeftFootRotation = new quaternion(0.00529496101912f, 0.111447571125f, 0.144230102543f, 0.98323399036f), RightClavicleMotion = new quaternion(-0.0125299906311f, -0.334856939773f, 0.00259793776327f, 0.942182084281f), LeftClavicleMotion = new quaternion(0.00927345499574f, 0.22529513912f, 0.0595379030423f, 0.972425494021f), RightAnkle = new float3(0.402240857745f, 1.56569306982f, -0.0763910177739f), LeftAnkle = new float3(0.0872344563015f, 0.951568069353f, -0.275417688352f) }; // I15 frame 900
                case 7: return new SourceKey { T = 0.547413793f, Hips = new float3(0.273851492f, 2.169925449f, -0.125865098f), RightSole = new float3(0.449674673f, 1.448010014f, -0.018265959f), RightKnee = new float3(0.132230662f, -0.320824918f, 0.381378619f), RightReach = new float3(0.046621567f, -0.627000976f, 0.015930948f), RightPalm = new float3(0.147036673f, 1.519058843f, 0.345664315f), RightElbow = new float3(0.105700644f, -0.319651379f, -0.029742431f), RightArmReach = new float3(-0.043529778f, -0.578833283f, -0.036064974f), LeftSole = new float3(0.190526941f, 1.295341849f, -0.304616336f), LeftKnee = new float3(-0.167589525f, -0.441316260f, 0.207405248f), LeftReach = new float3(0.041515455f, -0.727288648f, -0.122927306f), LeftPalm = new float3(-0.250266246f, 1.541820308f, 0.008082878f), LeftElbow = new float3(-0.179254217f, -0.231944463f, -0.168237730f), LeftArmReach = new float3(-0.221807716f, -0.513147751f, -0.260967789f), PelvisRotation = new quaternion(0.470125838f, -0.082942346f, 0.165774927f, 0.862914212f), SpineRotation = new quaternion(0.699470068f, -0.063424424f, 0.260069944f, 0.662633074f), ChestRotation = new quaternion(0.725608850f, -0.074337485f, 0.284365660f, 0.622175141f), Pitch = math.radians(88.238278252f), Pelvis = math.radians(47.192389320f), RightFootRotation = new quaternion(0.0159164303392f, 0.156115418449f, 0.0304958035381f, 0.98713963011f), LeftFootRotation = new quaternion(0.275201487266f, -0.240140892141f, 0.0243848262633f, 0.930592216589f), RightClavicleMotion = new quaternion(-0.0290091251836f, -0.338050239166f, 0.0259231559866f, 0.940323612614f), LeftClavicleMotion = new quaternion(-0.0500314263443f, 0.281574831921f, -0.049644998692f, 0.956947148233f), RightAnkle = new float3(0.409322360797f, 1.55951187422f, -0.0813944498903f), LeftAnkle = new float3(0.226517645397f, 1.42604939931f, -0.277332103357f) }; // I15 frame 930
                case 8: return new SourceKey { T = 0.676724138f, Hips = new float3(0.145360928f, 2.266421262f, -0.038254862f), RightSole = new float3(0.450514807f, 1.469677285f, -0.017864536f), RightKnee = new float3(0.191759242f, -0.352863500f, 0.323386721f), RightReach = new float3(0.178950164f, -0.674236379f, -0.038801208f), RightPalm = new float3(0.287293137f, 1.756192663f, 0.523282705f), RightElbow = new float3(0.171286529f, -0.290323219f, 0.024649454f), RightArmReach = new float3(0.150580564f, -0.586564029f, 0.060671649f), LeftSole = new float3(-0.010460952f, 1.446090746f, 0.193438905f), LeftKnee = new float3(-0.146399666f, -0.283783727f, 0.404842143f), LeftReach = new float3(-0.017338650f, -0.701212400f, 0.195745866f), LeftPalm = new float3(-0.236746677f, 1.758929520f, 0.382505760f), LeftElbow = new float3(-0.181023641f, -0.272349141f, -0.085385178f), LeftArmReach = new float3(-0.140315435f, -0.558172859f, -0.007074276f), PelvisRotation = new quaternion(0.335461380f, -0.058816295f, 0.040046698f, 0.939362852f), SpineRotation = new quaternion(0.612670888f, -0.070512211f, 0.141702772f, 0.774327280f), ChestRotation = new quaternion(0.651348941f, -0.084067559f, 0.170427874f, 0.734596176f), Pitch = math.radians(68.889055530f), Pelvis = math.radians(29.647515806f), RightFootRotation = new quaternion(0.0980594913977f, 0.16514590518f, 0.00147344357551f, 0.981381167087f), LeftFootRotation = new quaternion(0.00315224715418f, -0.131517604656f, 0.00677323581064f, 0.991285683484f), RightClavicleMotion = new quaternion(-0.0167760906853f, -0.317858526161f, 0.0111021015106f, 0.947924714031f), LeftClavicleMotion = new quaternion(-0.0456046949183f, 0.314424118788f, -0.0303115687876f, 0.947701901509f), RightAnkle = new float3(0.418038766255f, 1.59256804885f, -0.0629553239724f), LeftAnkle = new float3(0.0342946039627f, 1.56482569622f, 0.14339025806f) }; // I15 frame 990
                case 9: return new SourceKey { T = 0.870689655f, Hips = new float3(0.195204680f, 2.532732802f, 0.217102618f), RightSole = new float3(0.320277368f, 1.442974180f, 0.303558091f), RightKnee = new float3(0.026370012f, -0.504121495f, 0.105020797f), RightReach = new float3(0.027130520f, -0.978071356f, 0.005042565f), RightPalm = new float3(0.558192595f, 2.427234378f, 0.379284433f), RightElbow = new float3(0.192518016f, -0.260252121f, -0.097159092f), RightArmReach = new float3(0.212820224f, -0.550758107f, -0.028755543f), LeftSole = new float3(-0.072413438f, 1.455740159f, 0.307805216f), LeftKnee = new float3(-0.103371955f, -0.490991788f, 0.118762497f), LeftReach = new float3(-0.149060212f, -0.963853922f, 0.024217903f), LeftPalm = new float3(-0.150625391f, 2.422860323f, 0.278208130f), LeftElbow = new float3(-0.150825430f, -0.249209759f, -0.171407200f), LeftArmReach = new float3(-0.191464175f, -0.531556262f, -0.081330024f), PelvisRotation = new quaternion(0.086334070f, -0.021591786f, 0.012335344f, 0.995955854f), SpineRotation = new quaternion(0.180527016f, -0.020314761f, 0.012926603f, 0.983275246f), ChestRotation = new quaternion(0.216554833f, -0.021860163f, 0.031659939f, 0.975512063f), Pitch = math.radians(17.023610203f), Pelvis = math.radians(0.443886255f), RightFootRotation = new quaternion(0.00402771061032f, -0.0459002539471f, -0.00616524824079f, 0.998918882567f), LeftFootRotation = new quaternion(-0.0428553697074f, 0.025601023566f, 0.019699599774f, 0.998558926978f), RightClavicleMotion = new quaternion(0.0521708301227f, -0.11832127767f, -0.123489756285f, 0.983884424019f), LeftClavicleMotion = new quaternion(0.0531723968569f, 0.0818514466816f, 0.190598434402f, 0.976803600368f), RightAnkle = new float3(0.316881238022f, 1.55455249116f, 0.228845139354f), LeftAnkle = new float3(-0.0484015709857f, 1.56898783451f, 0.234620565085f) }; // I15 frame 1080
                default: return HighBoundary(9);
            }
        }

        /// <summary>Measured controller-to-edge walking entry, adapted to target leg length.</summary>
        public static float ApproachStandoff(in UHPABodyData body, float capsuleRadius, float height)
            => math.max(math.max(0f,capsuleRadius),
                -math.lerp(LowPrelude(0).Hips.z,HighKey(0).Hips.z,
                    HeightBlend(height/body.MinimumLegReach))*body.MinimumLegReach+body.HipsReference.z);
        public static float ApproachStandoff(in UHPABodyData body, float capsuleRadius)
            => ApproachStandoff(body,capsuleRadius,SourceHeightOverLeg*body.MinimumLegReach);
        /// <summary>The initial face query must reach either measured walking start.</summary>
        public static float ApproachQueryDistance(in UHPABodyData body, float capsuleRadius)
            => math.max(math.max(0f,capsuleRadius)+UHPAMantleQuery.FaceReachFraction*body.MinimumLegReach,
                math.max(ApproachStandoff(body,capsuleRadius),
                    ApproachStandoff(body,capsuleRadius,HighHeightOverLeg*body.MinimumLegReach)));

        public static float Duration(in UHPABodyData body)
            => SourceDuration * math.sqrt(math.max(body.MinimumLegReach, 1e-4f) / SourceLegLength);

        public static float HeightBlend(float heightOverLeg)
            => math.saturate((heightOverLeg - SourceHeightOverLeg) / (HighHeightOverLeg - SourceHeightOverLeg));
        private static float Blend(in UHPAMantlePlan p) => HeightBlend(p.Height / p.ReferenceLegLength);
        private static float MeasuredHeight(in UHPAMantlePlan p) => math.lerp(
            math.lerp(SourceHeightOverLeg,LowerHeightOverLeg,LowerReferenceBlend(p)),HighHeightOverLeg,Blend(p));
        public static float Duration(in UHPABodyData body, float height)
            => math.lerp(SourceDuration, HighDuration, HeightBlend(height / body.MinimumLegReach))
                * math.sqrt(math.max(body.MinimumLegReach, 1e-4f) / SourceLegLength);
        /// <summary>Approved first-palm-contact to upright standing duration; height interpolation is
        /// independent of body size. Zero new fields retain defaults for old serialized profiles.</summary>
        public static float ClimbDuration(in UHPABodyData body, in UHPAGaitSettings s, float height)
            => math.lerp(s.MantleLowClimbSeconds > 0f ? s.MantleLowClimbSeconds : 1f,
                s.MantleHighClimbSeconds > 0f ? s.MantleHighClimbSeconds : 1.5f,
                HeightBlend(height / body.MinimumLegReach));
        public static float ApproachDuration(in UHPABodyData body, float height)
            => math.lerp(SourceDuration*(FirstHandContact-LowSourceStart), HighDuration*HighFirstHandContact,
                HeightBlend(height/body.MinimumLegReach))*math.sqrt(math.max(body.MinimumLegReach,1e-4f)/SourceLegLength);
        /// <summary>Nominal approach plus contact-to-standing time. The final plan retains additional
        /// source follow-through after StandingTime and therefore has a longer Duration.</summary>
        public static float Duration(in UHPABodyData body, in UHPAGaitSettings s, float height)
            => ApproachDuration(body, height) + ClimbDuration(body, s, height);
        /// <summary>Measured preplant hand apex: I7 f570, I15 f780, blended in their normalized clocks.</summary>
        public static float HandReachApex(in UHPAMantlePlan p) => p.HandApexTime > 0f ? p.HandApexTime
            : math.lerp(PlanTime(p, 30f / 420f, false), PlanTime(p, HighHandApex, true), Blend(p));
        /// <summary>Body-calibrated support fraction produced by preserving the captured ankle projection.
        /// Estimated source heel/toe markers are ankle/metatarsal proxies, not a full shoe outline.</summary>
        public static float InitialLeadSupportFraction(in UHPAMantlePlan p) => p.ReferenceLeadSupportFraction;

        private static float3 CapturedLeadAnkle(bool high)
        {
            var key = high ? HighKey(4) : Key(3); // I15 f885 / I7 f645, mirrored lead right.
            // Measured neutral source hip sockets, in source leg lengths; reconstruction preserves the
            // canonical fixed prop edge used by the existing Hips/Reach channels.
            float3 socket = high ? new float3(.094729268102f, -.001634246708f, .002747678412f)
                : new float3(.094679318852f, -.002295469321f, .003796331959f);
            return key.Hips + math.rotate(key.PelvisRotation, socket) + key.RightReach;
        }
        public static float RecenterOff(in UHPAMantlePlan p) => p.RecenterOffTime > 0f ? p.RecenterOffTime : math.lerp(LeadRecenterOff, HighRecenterOff, Blend(p));
        public static float RecenterOn(in UHPAMantlePlan p) => p.RecenterOnTime > 0f ? p.RecenterOnTime : math.lerp(LeadRecenterOn, HighRecenterOn, Blend(p));

        /// <summary>Neutral hips measured above calibrated soles, independent of the imported model origin.</summary>
        public static float StandingHipHeight(in UHPABodyData body, in UHPAGaitSettings s)
            => body.HipsReference.y - math.min(body.LeftLeg.ContactReference.y, body.RightLeg.ContactReference.y)
                - s.PelvisRestLowerFraction * body.MinimumLegReach;

        private static float Smooth(float t) => GaitMath.SmootherStep(t);
        private static float3 World(in UHPAMantlePlan p, float3 local)
            => p.EdgePoint + p.Right * (p.Lateral + local.x) + new float3(0f, local.y - p.Height, 0f) + p.Into * local.z;
        private static float3 Vector(in UHPAMantlePlan p, float3 local)
            => p.Right * local.x + new float3(0, local.y, 0) + p.Into * local.z;

        private static float3 SoleOffset(in UHPALimbData leg, quaternion rotation)
            => math.rotate(math.mul(rotation, math.inverse(leg.EndRotationInRoot)), leg.EndReference - leg.ContactReference);

        private static float3 Neutral(in UHPAMantlePlan p, in UHPABodyData body, in UHPAGaitSettings s, bool left)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            float half = GaitMath.HipWidth(body) * s.MinimumHalfWidthFraction;
            float lateral = left ? math.min(leg.ContactReference.x, -half) : math.max(leg.ContactReference.x, half);
            return GaitMath.Project(p.EdgePoint + p.Into * (p.StandDepth + leg.ContactReference.z)
                + p.Right * (p.Lateral + lateral), p.EdgePoint, p.TopNormal);
        }

        /// <summary>Retarget the measured clip once; no candidate poses, time scans or clearance search.</summary>
        public static bool TryPlan(in UHPAMantleResult result, in UHPABodyData body, in UHPAGaitSettings s,
            in UHPAMantleQueryInput input, out UHPAMantlePlan p)
        {
            p = default;
            if (result.Allowed == 0 || body.MinimumLegReach <= 0f) return false;
            float l = body.MinimumLegReach;
            p.Valid = p.ReferenceDriven = 1;
            p.ReferenceLegLength = l;
            p.ReferenceHipsReference = body.HipsReference;
            p.ReferenceHipToSpine = body.SpineReference - body.HipsReference;
            p.ReferenceSpineToChest = body.ChestReference - body.SpineReference;
            p.ReferenceChestToNeck = body.NeckReference - body.ChestReference;
            CacheArmReference(ref p,body,s,true);
            CacheArmReference(ref p,body,s,false);
            p.Class = result.Class;
            p.Height = result.Height;
            p.Into = result.Into; p.Right = result.Right;
            p.EdgePoint = result.EdgePoint;
            p.TopNormal = math.normalizesafe(result.TopNormal, new float3(0, 1, 0));
            p.StartRoot = input.RootPosition; p.StartRotation = input.RootRotation;
            p.Rotation = quaternion.LookRotationSafe(p.Into, new float3(0, 1, 0));
            p.CapsuleRadius = math.max(input.CapsuleRadius, 0f);
            p.HipsForward = body.HipsReference.z;
            p.StartDepth = math.dot(input.RootPosition - p.EdgePoint, p.Into);
            p.Lateral = math.dot(input.RootPosition - p.EdgePoint, p.Right);
            p.StandDepth = UHPAMantleQuery.StandDepth(body, s, p.CapsuleRadius);
            // A torso-origin model can have negative bind contact depth. Include the complete calibrated
            // footprint when choosing the final controller depth, not just a nominal foot length.
            for (int side = 0; side < 2; side++)
            {
                var leg = side == 0 ? body.LeftLeg : body.RightLeg;
                quaternion foot = GaitMath.FootRotation(p.Rotation, leg, p.TopNormal, s);
                quaternion soleRotation = math.mul(foot, math.inverse(leg.EndRotationInRoot));
                float3 ankleOffset = SoleOffset(leg, foot);
                for (int point = 0; point < 4; point++)
                {
                    float depth = leg.ContactReference.z + math.dot(ankleOffset + math.rotate(soleRotation,
                        FootClearance.SoleOffset(leg, s.FootLengthHeightFraction * body.Height, point)), p.Into);
                    p.StandDepth = math.max(p.StandDepth, -depth + ContactMargin * l);
                }
            }
            p.LeftPalm = result.LeftPalm; p.RightPalm = result.RightPalm;
            // Each height uses its recorded planted wrist layout. The query's half-palm inset
            // describes its probe, not the reference contact anchor. HOLD's
            // leading wrist is just inside the edge and the other is outside it with fingers gripping.
            // Snap that outside under-wrist point onto the real top at the existing contact margin.
            var referenceHands = Interpolate(Key(1), HighKey(1), Blend(p), 0f);
            p.LeftPalm += p.Right * (p.Lateral + referenceHands.LeftPalm.x * l - math.dot(p.LeftPalm - p.EdgePoint, p.Right));
            p.RightPalm += p.Right * (p.Lateral + referenceHands.RightPalm.x * l - math.dot(p.RightPalm - p.EdgePoint, p.Right));
            p.LeftPalm += p.Into * (math.max(ContactMargin, referenceHands.LeftPalm.z) * l
                - math.dot(p.LeftPalm - p.EdgePoint, p.Into));
            p.RightPalm += p.Into * (math.max(ContactMargin, referenceHands.RightPalm.z) * l
                - math.dot(p.RightPalm - p.EdgePoint, p.Into));
            p.LeftPalm = GaitMath.Project(p.LeftPalm, p.EdgePoint, p.TopNormal);
            p.RightPalm = GaitMath.Project(p.RightPalm, p.EdgePoint, p.TopNormal);
            p.LeftPalmUsed = (byte)(input.LeftHandHeld == 0 ? 1 : 0);
            p.RightPalmUsed = (byte)(input.RightHandHeld == 0 ? 1 : 0);
            p.StartVelocity = GaitMath.Planar(input.Velocity, new float3(0, 1, 0));
            p.ExitSpeed = math.max(0f, math.dot(p.StartVelocity, p.Into));
            float blend = Blend(p);
            // Construct geometry on the approved default phase schedule. Custom profile duration
            // retimes this completed clip once; it must not move tessellation knots through the approach.
            p.Duration = ApproachDuration(body, p.Height) + math.lerp(1f, 1.5f, blend);
            p.Times = new UHPAMantleTimes
            {
                HandPlant = math.lerp(HandPlant, HighHandPlant, blend),
                LeadOff = math.lerp(LeadOff, HighLeadOff, blend), LeadOn = math.lerp(LeadOn, HighLeadOn, blend),
                KneeOn = math.lerp(LeadOn, HighLeadOn, blend), KneeOff = math.lerp(LeadOn, HighLeadOn, blend),
                TrailOff = math.lerp(TrailOff, HighTrailOff, blend), TrailOn = math.lerp(TrailOn, HighTrailOn, blend),
                LeftRelease = math.lerp(LeftRelease, HighLeftRelease, blend), RightRelease = math.lerp(RightRelease, HighRightRelease, blend)
            };
            // Fast sequential timing adaptation: UE reference supports the overall duration, while
            // these per-phase ratios are explicit hypotheses preserving the I7/I15 contact order.
            float approach = ApproachDuration(body, p.Height) / p.Duration;
            float climb = 1f - approach;
            // Hypothesis: retain short contact acquisition, spend most high-box time on pull/feet,
            // compress the recorded recenter/settling. Seconds are measured from FIRST touch.
            p.FirstHandContactTime = approach;
            p.WeightTransferTime = approach + climb * math.lerp(.43f, .76f / 1.5f, blend);
            p.RecenterOffTime = approach + climb * math.lerp(.86f, 1.05f / 1.5f, blend);
            p.RecenterOnTime = approach + climb * math.lerp(.93f, 1.35f / 1.5f, blend);
            p.Times.HandPlant = approach + climb * math.lerp(.05f, .065f / 1.5f, blend);
            p.Times.LeadOn = approach + climb * math.lerp(.25f, .60f / 1.5f, blend);
            p.Times.TrailOn = approach + climb * math.lerp(.80f, .90f / 1.5f, blend);
            p.Times.KneeOn = p.Times.KneeOff = p.Times.LeadOn;
            p.Times.LeadOff = math.lerp(PlanTime(p, LeadOff, false), PlanTime(p, HighLeadOff, true), blend);
            p.Times.TrailOff = math.lerp(PlanTime(p, LowTrailOff(p), false), PlanTime(p, HighTrailOff, true), blend);
            p.Times.LeftRelease = math.lerp(PlanTime(p, LeftRelease, false), PlanTime(p, HighLeftRelease, true), blend);
            p.Times.RightRelease = math.lerp(PlanTime(p, RightRelease, false), PlanTime(p, HighRightRelease, true), blend);
            p.FootCaptureTime=math.lerp(PlanTime(p,0f,false),PlanTime(p,74f/464f,true),blend);
            p.HandApexTime = math.lerp(PlanTime(p, 30f / 420f, false), PlanTime(p, HighHandApex, true), blend);
            p.LeadRiseTime = math.lerp(PlanTime(p, LowLeadRise(p), false), PlanTime(p, 179f / 464f, true), blend);
            p.TrailRiseTime = math.lerp(PlanTime(p, LowTrailRise(p), false), PlanTime(p, 239f / 464f, true), blend);
            p.LeadCrossTime = math.lerp(PlanTime(p, LowLeadCross(p), false),
                PlanTime(p, math.lerp(HighLeadOff, HighLeadOn, .8f), true), blend);
            p.TrailCrossTime = math.lerp(PlanTime(p, math.lerp(LowTrailOff(p), TrailOn, .8f), false),
                PlanTime(p, math.lerp(HighTrailOff, HighTrailOn, .8f), true), blend);
            p.HipStandHeight = p.EdgePoint.y + StandingHipHeight(body, s);
            p.LeadLanding = Neutral(p, body, s, false);
            p.TrailLanding = Neutral(p, body, s, true);

            CacheSourceGripWidth(ref p,body,s);
            p.ReferenceLeadPlant = p.EdgePoint + p.Right * (p.Lateral + Source(p, p.Times.LeadOn).RightSole.x * l);
            quaternion leadRotation = FlatReferenceFootRotation(p,p.Times.LeadOn,body.RightLeg,s,false,s.FootLengthHeightFraction*body.Height);
            float3 leadOffset = SoleOffset(body.RightLeg, leadRotation);
            quaternion sole = math.mul(leadRotation, math.inverse(body.RightLeg.EndRotationInRoot));
            float heel = 0f, toe = 0f, inward = 0f;
            for (int k = 0; k < 4; k++)
            {
                float3 point = leadOffset + math.rotate(sole, FootClearance.SoleOffset(body.RightLeg, s.FootLengthHeightFraction * body.Height, k));
                heel = math.max(heel, -math.dot(point, p.Into));
                toe = math.max(toe, math.dot(point, p.Into));
                inward = math.max(inward, -math.dot(point, p.Right));
            }
            // Preserve the actual ankle's measured projection, adapting only its height to the target's
            // calibrated flat sole. Source "heel" is below the ankle, not the posterior shoe boundary.
            float lowContactDepth=math.lerp(CapturedLeadAnkle(false).z,LowerSource(LeadOn).RightAnkle.z,LowerReferenceBlend(p));
            float ankleDepth=math.lerp(lowContactDepth,CapturedLeadAnkle(true).z,blend)*l;
            float contactDepth = ankleDepth - math.dot(leadOffset, p.Into);
            contactDepth = math.max(contactDepth, ContactMargin * l - toe);
            p.ReferenceLeadPlant += p.Into * contactDepth;
            float outsideHand = math.dot(Palm(p, p.Times.LeadOn, false) - p.EdgePoint, p.Right) + inward
                + CrawlContact.PalmDepth(body.RightArm, body, s) + ContactMargin * l;
            float lateral = math.dot(p.ReferenceLeadPlant - p.EdgePoint, p.Right);
            if (lateral < outsideHand) p.ReferenceLeadPlant += p.Right * (outsideHand - lateral);
            p.ReferenceLeadPlant = GaitMath.Project(p.ReferenceLeadPlant, p.EdgePoint, p.TopNormal);
            p.ReferenceLeadSupportFraction = math.saturate((math.dot(p.ReferenceLeadPlant - p.EdgePoint, p.Into) + toe)
                / math.max(heel + toe, 1e-6f));
            // The recorded trailing touchdown is retargeted to the final gait stance. It stays planted there.
            p.PeakPitch = math.radians(86.678909f);
            p.PeakPitchTime = p.Times.TrailOn;
            var poses = new UHPAMantleReferencePoses();
            // Union of both measured pose schedules and contact boundaries. Sorting samples is clip
            // construction, not a candidate-pose or clearance search; every sample is retained once.
            var times = new FixedList512Bytes<float>();
            AddTime(ref times,0f);
            for (int i = 0; i < KeyCount; i++)
            {
                AddTime(ref times, PlanTime(p, Key(i).T, false));
                if (blend > 0f) AddTime(ref times, PlanTime(p, HighKey(i).T, true));
            }
            if(LowerReferenceBlend(p)>0f)
            {
                for(int i=8;i<LowerKeyCount;i++) AddTime(ref times,PlanTime(p,LowerKey(i).T,false));
                AddTime(ref times,p.TrailRiseTime);
            }
            if (blend > 0f)
                for (int i = 0; i < HighBoundaryCount; i++)
                    if (math.abs(HighBoundary(i).T - HighHandApex) > 1e-6f)
                        AddTime(ref times, PlanTime(p, HighBoundary(i).T, true));
            AddTime(ref times, PlanTime(p, 30f / 420f, false));
            // Exact contact clocks come LAST: they must replace a numerically adjacent mapped source
            // knot, otherwise a one-ULP-after-release sample can skip that key's planted-arm adaptation.
            AddTime(ref times, p.Times.HandPlant);
            AddTime(ref times, p.FirstHandContactTime);
            AddTime(ref times, p.Times.LeadOff); AddTime(ref times, p.Times.TrailOff);
            AddTime(ref times, FreeFootCrossingTime(p, false));
            AddTime(ref times, FreeFootCrossingTime(p, true));
            AddTime(ref times, p.Times.LeadOn); AddTime(ref times, p.Times.TrailOn);
            AddTime(ref times, p.Times.LeftRelease); AddTime(ref times, p.Times.RightRelease);
            AddTime(ref times, RecenterOff(p)); AddTime(ref times, RecenterOn(p));
            for (int i = 0; i < times.Length; i++) AddPose(ref poses, p, body, s, times[i]);
            BakeFloorDeparture(ref poses,p,body,s);
            p.ReferencePoses = poses;
            RetimeStanding(ref p, body, s);
            CachePoleAnticipation(ref p,body,s);
            p.Hip0 = LegacyKey(p, 0f);
            p.Hip1 = LegacyKey(p, p.Times.HandPlant);
            p.Hip2 = LegacyKey(p, p.Times.LeadOn);
            p.Hip3 = LegacyKey(p, p.Times.TrailOn);
            p.Hip4 = LegacyKey(p, 1f);
            p.Hip0.DepthRate = math.dot(p.StartVelocity, p.Into) * p.Duration;
            p.Hip4.DepthRate = p.ExitSpeed * p.Duration;
            return true;
        }

        /// <summary>Same geometric standing tolerance as the physical contact oracle, in leg lengths.</summary>
        public const float StandingHeightTolerance = .01f;

        // Positive rational-quadratic scalar clock, not a pose search. Unit incoming velocity joins
        // the scaled contact clock at stable hand plant without moving the recorded source keys.
        private static float RetimedClock(float time, float hand, float oldDuration, float newDuration,
            float scale, float joinSeconds)
        {
            float first=hand*oldDuration, elapsed=(time-hand)*oldDuration;
            if(elapsed<=0f) return time*oldDuration/newDuration;
            if(elapsed>=joinSeconds) return (first+elapsed*scale)/newDuration;
            double u=(double)elapsed/joinSeconds, cross=u*(1d-u), rate=scale;
            double warped=rate*joinSeconds*(rate*u*u+cross)/(rate+(1d-rate)*cross);
            return (float)((first+warped)/newDuration);
        }

        private static float CanonicalClock(in UHPAMantlePlan p,float time)
        {
            if(p.SourceClockScale<=0f) return time;
            float first=p.SourceClockFirstSeconds, scale=p.SourceClockScale;
            float elapsed=time*p.Duration-first, span=p.SourceClockJoinSeconds;
            if(time==p.FirstHandContactTime) return first/p.SourceClockDuration;
            if(time==p.Times.HandPlant) return (first+span)/p.SourceClockDuration;
            if(elapsed<=0f) return time*p.Duration/p.SourceClockDuration;
            if(elapsed>=scale*span) return (first+elapsed/scale)/p.SourceClockDuration;
            double v=(double)elapsed/((double)scale*span), rate=scale;
            double a=(1d-rate)*(v-1d), b=1d-v*(1d-rate), c=-rate*v;
            double u=2d*c/(-b-math.sqrt(math.max(0d,b*b-4d*a*c)));
            return (float)((first+span*u)/p.SourceClockDuration);
        }

        private static void RetimeStanding(ref UHPAMantlePlan p, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float hand = p.FirstHandContactTime, oldDuration = p.Duration;
            float lower = math.max(RecenterOn(p), math.max(p.Times.LeftRelease, p.Times.RightRelease));
            float upper = 1f;
            // The final source rise is monotone. This inverts only that scalar event clock, not a pose
            // or collision constraint; geometry remains the already retargeted reference clip.
            for (int i = 0; i < 24; i++)
            {
                float middle = (lower + upper) * .5f;
                if (IsStandingHeight(p, middle)) upper = middle; else lower = middle;
            }
            float standing = upper;
            float elapsed = (standing - hand) * oldDuration;
            if (elapsed <= 1e-6f) { p.StandingTime = standing; return; }
            float scale = ClimbDuration(body, s, p.Height) / elapsed;
            float newDuration = hand * oldDuration + (1f - hand) * oldDuration * scale;
            float joinSeconds=(p.Times.HandPlant-hand)*oldDuration;
            var poses = p.ReferencePoses;
            for (int i = 0; i < poses.Length; i++)
            {
                var key = poses[i];
                key.Time = RetimedClock(key.Time, hand, oldDuration, newDuration, scale, joinSeconds);
                poses[i] = key;
            }
            var times = p.Times;
            times.HandPlant = RetimedClock(times.HandPlant,hand,oldDuration,newDuration,scale,joinSeconds);
            times.LeadOff = RetimedClock(times.LeadOff,hand,oldDuration,newDuration,scale,joinSeconds);
            times.LeadOn = RetimedClock(times.LeadOn,hand,oldDuration,newDuration,scale,joinSeconds);
            times.TrailOff = RetimedClock(times.TrailOff,hand,oldDuration,newDuration,scale,joinSeconds);
            times.TrailOn = RetimedClock(times.TrailOn,hand,oldDuration,newDuration,scale,joinSeconds);
            times.KneeOn = RetimedClock(times.KneeOn,hand,oldDuration,newDuration,scale,joinSeconds);
            times.KneeOff = RetimedClock(times.KneeOff,hand,oldDuration,newDuration,scale,joinSeconds);
            times.LeftRelease = RetimedClock(times.LeftRelease,hand,oldDuration,newDuration,scale,joinSeconds);
            times.RightRelease = RetimedClock(times.RightRelease,hand,oldDuration,newDuration,scale,joinSeconds);
            p.HandApexTime = RetimedClock(p.HandApexTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.FootCaptureTime = RetimedClock(p.FootCaptureTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.FirstHandContactTime = RetimedClock(p.FirstHandContactTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.LeadRiseTime = RetimedClock(p.LeadRiseTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.TrailRiseTime = RetimedClock(p.TrailRiseTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.LeadCrossTime = RetimedClock(p.LeadCrossTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.TrailCrossTime = RetimedClock(p.TrailCrossTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.WeightTransferTime = RetimedClock(p.WeightTransferTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.PeakPitchTime = RetimedClock(p.PeakPitchTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.RecenterOffTime = RetimedClock(p.RecenterOffTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.RecenterOnTime = RetimedClock(p.RecenterOnTime,hand,oldDuration,newDuration,scale,joinSeconds);
            p.StandingTime = RetimedClock(standing,hand,oldDuration,newDuration,scale,joinSeconds);
            p.ReferencePoses = poses;
            p.Times = times;
            p.Duration = newDuration;
            p.SourceClockDuration=oldDuration;
            p.SourceClockFirstSeconds=hand*oldDuration;
            p.SourceClockJoinSeconds=joinSeconds;
            p.SourceClockScale=scale;
            // Float resampling after a time transform can move a threshold by one ULP. Invert the
            // exact acceptance predicate in the final clip clock instead of offsetting its tolerance.
            lower = math.max(RecenterOn(p), math.max(p.Times.LeftRelease, p.Times.RightRelease));
            upper = 1f;
            for (int i = 0; i < 24; i++)
            {
                float middle = (lower + upper) * .5f;
                if (IsStandingHeight(p, middle)) upper = middle; else lower = middle;
            }
            p.StandingTime = upper;
        }

        private static bool IsStandingHeight(in UHPAMantlePlan p, float time)
            => math.abs(Sample(p, time).Hips.y - p.HipStandHeight) <= StandingHeightTolerance * p.ReferenceLegLength;

        private static UHPAMantleKey LegacyKey(in UHPAMantlePlan p, float t)
        {
            float3 hip = Sample(p, t).Hips;
            return new UHPAMantleKey { T = t, Height = hip.y, Depth = math.dot(hip - p.EdgePoint, p.Into) };
        }

        // Measured contact-boundary pose570 supplements the ten artistic keys. Its hand apex and floor
        // departure cannot be reconstructed by interpolating straight from walking540 to planted600.
        private static SourceKey Departure => new SourceKey
        {
            T = 30f / 420f,
            RightFootRotation = new quaternion(0.137588209669f, 0.0887932931383f, -0.032764383985f, 0.985957266212f), LeftFootRotation = new quaternion(0.000154593041501f, 0.192048292996f, 0.0169344273557f, 0.981239346148f), RightClavicleMotion = new quaternion(0.026573327256f, -0.305099171976f, -0.0582028089765f, 0.950168820034f), LeftClavicleMotion = new quaternion(0.043700486564f, 0.218064319444f, 0.130935002141f, 0.966123307489f), RightAnkle = new float3(0.0629803427455f, 0.151297188771f, -0.864219989098f), LeftAnkle = new float3(-0.037068731084f, 0.117854459061f, -0.465311186789f),
            Hips = new float3(-0.026790182f, 1.065349316f, -0.642841576f),
            RightSole = new float3(0.074065965f, 0.021770439f, -0.816730362f),
            LeftSole = new float3(-0.031811188f, 0.002254173f, -0.389149430f),
            RightKnee = new float3(0.076065604f, -0.507864750f, 0.046375065f),
            RightReach = new float3(-0.001646240f, -0.919434386f, -0.196927216f),
            RightElbow = new float3(0.164524986f, -0.238763123f, 0.173660422f),
            RightArmReach = new float3(-0.015530672f, -0.384660153f, 0.362813719f),
            RightPalm = new float3(0.067587767f, 1.156210460f, -0.057810989f),
            LeftKnee = new float3(0.058373790f, -0.462859377f, 0.219583527f),
            LeftReach = new float3(0.081138217f, -0.942112598f, 0.153079192f),
            LeftElbow = new float3(-0.192332425f, -0.262469277f, 0.091391241f),
            LeftArmReach = new float3(-0.112612624f, -0.388907782f, 0.350510925f),
            LeftPalm = new float3(-0.291462215f, 1.109353997f, -0.067630447f),
            PelvisRotation = new quaternion(0.091144670f, 0.150854000f, 0.030475290f, 0.983873456f),
            SpineRotation = new quaternion(0.143737538f, 0.102408140f, 0.062913018f, 0.982290204f),
            ChestRotation = new quaternion(0.191549113f, 0.086314844f, 0.062114234f, 0.975705133f),
            Pitch = math.radians(15.376404958f),
            Pelvis = math.radians(2.951730909f),
        };

        private static SourceKey LowSource(float t)
        {
            if(t < 0f)
            {
                int i=0;
                for(;i<7 && t>LowPrelude(i+1).T;i++) { }
                var before=LowPrelude(i); var after=LowPrelude(i+1);
                return Interpolate(before,after,math.saturate((t-before.T)/(after.T-before.T)),t);
            }
            SourceKey a, b;
            float u;
            const float departure = 30f / 420f;
            if (t < HandPlant)
            {
                a = t <= departure ? Key(0) : Departure;
                b = t <= departure ? Departure : Key(1);
                float start = t <= departure ? 0f : departure;
                float end = t <= departure ? departure : HandPlant;
                u = math.saturate((t - start) / (end - start));
            }
            else
            {
                int i = 0;
                for (; i < KeyCount - 2 && t > Key(i + 1).T; i++) { }
                a = Key(i); b = Key(i + 1);
                u = math.saturate((t - a.T) / (b.T - a.T));
            }
            return Interpolate(a, b, u, t);
        }

        private static SourceKey Interpolate(in SourceKey a, in SourceKey b, float u, float t)
        {
            // Measured keys are authoritative. Endpoint lerp/slerp can round or renormalize a key
            // differently on Mono and Burst even when no interpolation is requested.
            if (u <= 0f) { var key = a; key.T = t; return key; }
            if (u >= 1f) { var key = b; key.T = t; return key; }
            return new SourceKey
            {
                T = t, Hips = math.lerp(a.Hips, b.Hips, u),
                PelvisRotation = math.slerp(a.PelvisRotation, b.PelvisRotation, Smooth(u)),
                RightFootRotation = math.slerp(a.RightFootRotation, b.RightFootRotation, Smooth(u)),
                LeftFootRotation = math.slerp(a.LeftFootRotation, b.LeftFootRotation, Smooth(u)),
                RightClavicleMotion = math.slerp(a.RightClavicleMotion, b.RightClavicleMotion, Smooth(u)),
                LeftClavicleMotion = math.slerp(a.LeftClavicleMotion, b.LeftClavicleMotion, Smooth(u)),
                RightAnkle = math.lerp(a.RightAnkle, b.RightAnkle, u), LeftAnkle = math.lerp(a.LeftAnkle, b.LeftAnkle, u),
                SpineRotation = math.slerp(a.SpineRotation, b.SpineRotation, Smooth(u)),
                ChestRotation = math.slerp(a.ChestRotation, b.ChestRotation, Smooth(u)),
                RightSole = math.lerp(a.RightSole, b.RightSole, u), LeftSole = math.lerp(a.LeftSole, b.LeftSole, u),
                RightPalm = math.lerp(a.RightPalm, b.RightPalm, u), LeftPalm = math.lerp(a.LeftPalm, b.LeftPalm, u),
                RightKnee = math.lerp(a.RightKnee, b.RightKnee, u), LeftKnee = math.lerp(a.LeftKnee, b.LeftKnee, u),
                RightReach = math.lerp(a.RightReach, b.RightReach, u), LeftReach = math.lerp(a.LeftReach, b.LeftReach, u),
                RightElbow = math.lerp(a.RightElbow, b.RightElbow, u), LeftElbow = math.lerp(a.LeftElbow, b.LeftElbow, u),
                RightArmReach = math.lerp(a.RightArmReach, b.RightArmReach, u), LeftArmReach = math.lerp(a.LeftArmReach, b.LeftArmReach, u),
                Pitch = math.lerp(a.Pitch, b.Pitch, u), Pelvis = math.lerp(a.Pelvis, b.Pelvis, u)
            };
        }

        // DATA ONLY: dedicated arm-source lookup. Never add these keys to body ReferencePoses.
        // Source frame =676+464*SourceTime(p,t,true); linear arm vectors, shortest-arc LOCAL clavicle q.
        private const int HighArmPreludeCount = 30;
        private static SourceKey HighArmPrelude(int i)
        {
            switch(i)
            {
                case 0: return new SourceKey { T = 0f, RightElbow = new float3(0.199745506893f, -0.250889252642f, -0.106726555297f), LeftElbow = new float3(-0.124938738554f, -0.242661407386f, -0.19934892825f), RightArmReach = new float3(0.181549803996f, -0.501384309968f, 0.0557729694992f), LeftArmReach = new float3(-0.164034306225f, -0.51059483517f, -0.072194817926f), RightPalm = new float3(0.311064227364f, 1.02398562452f, -1.43295895491f), LeftPalm = new float3(-0.355183492341f, 0.973586446191f, -1.60367236046f), RightClavicleMotion = new quaternion(0.0422202829582f, -0.0611250972492f, -0.116960402879f, 0.990354196412f), LeftClavicleMotion = new quaternion(0.0446070320552f, -0.00354341450078f, 0.205177589907f, 0.97770129053f) }; // raw676
                case 1: return new SourceKey { T = 0.00862068965517f, RightElbow = new float3(0.198442840336f, -0.24984217919f, -0.111505904945f), LeftElbow = new float3(-0.123094733108f, -0.244739642695f, -0.197950590289f), RightArmReach = new float3(0.180464148823f, -0.506216729059f, 0.0415751511629f), LeftArmReach = new float3(-0.156130879544f, -0.513040771511f, -0.0698566005289f), RightPalm = new float3(0.299587510428f, 1.0245721627f, -1.40084411225f), LeftPalm = new float3(-0.357238938638f, 0.973575905913f, -1.55347101623f), RightClavicleMotion = new quaternion(0.0418791004891f, -0.0602963930978f, -0.116331009548f, 0.990493605299f), LeftClavicleMotion = new quaternion(0.0453061384581f, 0.0028014099559f, 0.203874050676f, 0.977944209749f) }; // raw680
                case 2: return new SourceKey { T = 0.0193965517241f, RightElbow = new float3(0.198116603467f, -0.24863225146f, -0.114743440709f), LeftElbow = new float3(-0.123791548151f, -0.248932980094f, -0.192203710288f), RightArmReach = new float3(0.180763524063f, -0.511603431161f, 0.0267838788786f), LeftArmReach = new float3(-0.147602984029f, -0.515683995776f, -0.0589300667497f), RightPalm = new float3(0.287744786227f, 1.02768755034f, -1.36014461565f), LeftPalm = new float3(-0.36014022687f, 0.97638155606f, -1.48382992813f), RightClavicleMotion = new quaternion(0.0422084323328f, -0.0656643346109f, -0.115423345859f, 0.990244462055f), LeftClavicleMotion = new quaternion(0.0456633044417f, 0.0137600647974f, 0.198479957461f, 0.978943935949f) }; // raw685
                case 3: return new SourceKey { T = 0.0323275862069f, RightElbow = new float3(0.198517809367f, -0.24729127601f, -0.116927098632f), LeftElbow = new float3(-0.128498349348f, -0.255356253913f, -0.180320825262f), RightArmReach = new float3(0.181430301402f, -0.514364559159f, 0.0167322871502f), LeftArmReach = new float3(-0.138446490699f, -0.517138163762f, -0.0359040012179f), RightPalm = new float3(0.277057288247f, 1.03699953784f, -1.30872343683f), LeftPalm = new float3(-0.362137881899f, 0.98396911278f, -1.39319480379f), RightClavicleMotion = new quaternion(0.0431443470525f, -0.0724488177444f, -0.115671182239f, 0.989701930747f), LeftClavicleMotion = new quaternion(0.0445555742442f, 0.0275874526536f, 0.186567802849f, 0.981043418101f) }; // raw691
                case 4: return new SourceKey { T = 0.0452586206897f, RightElbow = new float3(0.199746434789f, -0.245729679945f, -0.118120821213f), LeftElbow = new float3(-0.136047755225f, -0.261569138308f, -0.165247803023f), RightArmReach = new float3(0.181177400248f, -0.513089168279f, 0.0147665290594f), LeftArmReach = new float3(-0.130478465142f, -0.515209429566f, -0.00675320195811f), RightPalm = new float3(0.269790965197f, 1.05144558746f, -1.25419468043f), LeftPalm = new float3(-0.361049225596f, 0.996744796864f, -1.29882005316f), RightClavicleMotion = new quaternion(0.0433101389876f, -0.0753690806746f, -0.115172503404f, 0.989534753305f), LeftClavicleMotion = new quaternion(0.0438245514888f, 0.0430520812062f, 0.176528416311f, 0.982376529252f) }; // raw697
                case 5: return new SourceKey { T = 0.0603448275862f, RightElbow = new float3(0.202690375987f, -0.243360690459f, -0.118010287867f), LeftElbow = new float3(-0.14644969444f, -0.268959918027f, -0.142994026847f), RightArmReach = new float3(0.181189653787f, -0.507040124016f, 0.0216171742293f), LeftArmReach = new float3(-0.117522094373f, -0.509638077593f, 0.0322833829072f), RightPalm = new float3(0.265333395991f, 1.06939466344f, -1.18482819839f), LeftPalm = new float3(-0.352406498749f, 1.01266924656f, -1.18637091256f), RightClavicleMotion = new quaternion(0.0424292381922f, -0.0788382953098f, -0.111865231783f, 0.989681995824f), LeftClavicleMotion = new quaternion(0.0428108253025f, 0.0611506693667f, 0.165708048305f, 0.983345652149f) }; // raw704
                case 6: return new SourceKey { T = 0.0711206896552f, RightElbow = new float3(0.206589129118f, -0.241104681305f, -0.115860720712f), LeftElbow = new float3(-0.152834169259f, -0.274437417169f, -0.124739981504f), RightArmReach = new float3(0.180725004521f, -0.499468464053f, 0.0326793605145f), LeftArmReach = new float3(-0.103461386073f, -0.502713743803f, 0.0621749721165f), RightPalm = new float3(0.262745891734f, 1.07854179514f, -1.13078709632f), LeftPalm = new float3(-0.338413352304f, 1.02196586746f, -1.10494101612f), RightClavicleMotion = new quaternion(0.044203396077f, -0.0855970873197f, -0.114287682546f, 0.988765656784f), LeftClavicleMotion = new quaternion(0.0422507139055f, 0.0773709685302f, 0.158303489451f, 0.983447312077f) }; // raw709
                case 7: return new SourceKey { T = 0.0818965517241f, RightElbow = new float3(0.210485831458f, -0.240411349394f, -0.110146902175f), LeftElbow = new float3(-0.159362368534f, -0.279239012079f, -0.104227884221f), RightArmReach = new float3(0.177048470083f, -0.490340545763f, 0.0507949897454f), LeftArmReach = new float3(-0.0882491819984f, -0.48982345417f, 0.0959771615647f), RightPalm = new float3(0.259239082713f, 1.08310509612f, -1.0708216043f), LeftPalm = new float3(-0.320257184979f, 1.03122853644f, -1.01937997742f), RightClavicleMotion = new quaternion(0.0453764241295f, -0.0932617574299f, -0.114901111858f, 0.987947852484f), LeftClavicleMotion = new quaternion(0.041549411867f, 0.097136042989f, 0.150356869185f, 0.982970522149f) }; // raw714
                case 8: return new SourceKey { T = 0.0905172413793f, RightElbow = new float3(0.212520982069f, -0.241737728649f, -0.103111323087f), LeftElbow = new float3(-0.165378444895f, -0.282963425957f, -0.0825585353269f), RightArmReach = new float3(0.17071959911f, -0.480748935551f, 0.071849358971f), LeftArmReach = new float3(-0.075382367516f, -0.475808950013f, 0.127670536916f), RightPalm = new float3(0.255218192071f, 1.08404773787f, -1.01705875567f), LeftPalm = new float3(-0.302583679524f, 1.03733206478f, -0.946561253438f), RightClavicleMotion = new quaternion(0.0448089132434f, -0.101630957952f, -0.111176689859f, 0.987574327993f), LeftClavicleMotion = new quaternion(0.0408715581592f, 0.113404784515f, 0.144334117964f, 0.982159117951f) }; // raw718
                case 9: return new SourceKey { T = 0.0991379310345f, RightElbow = new float3(0.214149055419f, -0.244218171705f, -0.0934446836006f), LeftElbow = new float3(-0.172367951189f, -0.285511743775f, -0.0548322513704f), RightArmReach = new float3(0.163386520885f, -0.46615812705f, 0.100593390542f), LeftArmReach = new float3(-0.0616162415745f, -0.456741015949f, 0.164027402463f), RightPalm = new float3(0.251384823014f, 1.0856637815f, -0.955992700997f), LeftPalm = new float3(-0.282077785154f, 1.04417868388f, -0.869530071805f), RightClavicleMotion = new quaternion(0.0443435265197f, -0.111286226082f, -0.107544938897f, 0.986956490256f), LeftClavicleMotion = new quaternion(0.0397217398348f, 0.130511033186f, 0.137514645792f, 0.981060026601f) }; // raw722
                case 10: return new SourceKey { T = 0.105603448276f, RightElbow = new float3(0.215598832147f, -0.246220955579f, -0.0844193510501f), LeftElbow = new float3(-0.178267588575f, -0.285463212565f, -0.0310751243994f), RightArmReach = new float3(0.158108768407f, -0.449439075504f, 0.127434941361f), LeftArmReach = new float3(-0.051833465f, -0.435745416505f, 0.194567567667f), RightPalm = new float3(0.249543713401f, 1.09089127599f, -0.905257576094f), LeftPalm = new float3(-0.265583402018f, 1.05422730071f, -0.808781326887f), RightClavicleMotion = new quaternion(0.0442876180966f, -0.11914171984f, -0.105473782249f, 0.986265247656f), LeftClavicleMotion = new quaternion(0.0388060371627f, 0.144809381871f, 0.132501726675f, 0.97977937661f) }; // raw725
                case 11: return new SourceKey { T = 0.114224137931f, RightElbow = new float3(0.221083358969f, -0.246635953468f, -0.0672837057895f), LeftElbow = new float3(-0.1863749864f, -0.281908087845f, 0.00514166052321f), RightArmReach = new float3(0.153157637581f, -0.417093789202f, 0.168968649794f), LeftArmReach = new float3(-0.04159607028f, -0.396692483132f, 0.240404409283f), RightPalm = new float3(0.250296522558f, 1.1065554167f, -0.83195234825f), LeftPalm = new float3(-0.244953392909f, 1.0780808875f, -0.722518683759f), RightClavicleMotion = new quaternion(0.0439056301914f, -0.12981051594f, -0.102148066669f, 0.985285389146f), LeftClavicleMotion = new quaternion(0.0369547086978f, 0.164188558617f, 0.124911118888f, 0.977790201987f) }; // raw729
                case 12: return new SourceKey { T = 0.122844827586f, RightElbow = new float3(0.229492949202f, -0.2443303991f, -0.04324216187f), LeftElbow = new float3(-0.195079525668f, -0.272487613613f, 0.0439172097648f), RightArmReach = new float3(0.151924522189f, -0.373623415577f, 0.215120776512f), LeftArmReach = new float3(-0.0348894770458f, -0.341998892496f, 0.286800480779f), RightPalm = new float3(0.256464545919f, 1.13441543893f, -0.75346266014f), LeftPalm = new float3(-0.227812206719f, 1.11963337742f, -0.634977173676f), RightClavicleMotion = new quaternion(0.0413899812396f, -0.139008971559f, -0.0947109197733f, 0.984882336604f), LeftClavicleMotion = new quaternion(0.0325102123196f, 0.180276153767f, 0.112394580891f, 0.976632506455f) }; // raw733
                case 13: return new SourceKey { T = 0.135775862069f, RightElbow = new float3(0.248045168535f, -0.229561523119f, 0.00305674510979f), LeftElbow = new float3(-0.20853367318f, -0.243247410101f, 0.107604120972f), RightArmReach = new float3(0.156193586664f, -0.283359819177f, 0.282617084137f), LeftArmReach = new float3(-0.036172002938f, -0.240293552459f, 0.35207841873f), RightPalm = new float3(0.273564234381f, 1.20973715973f, -0.63296894124f), LeftPalm = new float3(-0.212648895645f, 1.21356274004f, -0.506692915665f), RightClavicleMotion = new quaternion(0.0374627798628f, -0.151968918397f, -0.0839993044068f, 0.984096593239f), LeftClavicleMotion = new quaternion(0.0199900195979f, 0.20615398655f, 0.0824252521571f, 0.974836914952f) }; // raw739
                case 14: return new SourceKey { T = 0.14224137931f, RightElbow = new float3(0.259841275829f, -0.214105429201f, 0.0295908564108f), LeftElbow = new float3(-0.214406013843f, -0.223790675534f, 0.134840783863f), RightArmReach = new float3(0.159724597055f, -0.232008259794f, 0.310911122649f), LeftArmReach = new float3(-0.0416885205875f, -0.188093613118f, 0.376458954054f), RightPalm = new float3(0.284617679531f, 1.26017676169f, -0.574996618129f), LeftPalm = new float3(-0.210613260107f, 1.27090675784f, -0.448869808956f), RightClavicleMotion = new quaternion(0.0339318649749f, -0.157615022626f, -0.0757404662105f, 0.984006867334f), LeftClavicleMotion = new quaternion(0.0100650047622f, 0.216255939473f, 0.0606424344879f, 0.974399589214f) }; // raw742
                case 15: return new SourceKey { T = 0.150862068966f, RightElbow = new float3(0.274456711554f, -0.187194928689f, 0.0621756735156f), LeftElbow = new float3(-0.223590774158f, -0.193910451514f, 0.163218089457f), RightArmReach = new float3(0.16672049168f, -0.171342440813f, 0.340791104645f), LeftArmReach = new float3(-0.0557800376203f, -0.131486532235f, 0.402858995632f), RightPalm = new float3(0.302979632265f, 1.33064752909f, -0.500462181476f), LeftPalm = new float3(-0.213689681245f, 1.34516895131f, -0.377191739912f), RightClavicleMotion = new quaternion(0.0252712965941f, -0.170175943257f, -0.0564339125684f, 0.983471770524f), LeftClavicleMotion = new quaternion(-0.00281679972209f, 0.225022398775f, 0.0331864101071f, 0.973784189579f) }; // raw746
                case 16: return new SourceKey { T = 0.155172413793f, RightElbow = new float3(0.279923636233f, -0.173174123311f, 0.0767315001438f), LeftElbow = new float3(-0.227792107561f, -0.179003424321f, 0.174076914137f), RightArmReach = new float3(0.170314007387f, -0.147871075279f, 0.353914540629f), LeftArmReach = new float3(-0.0644683458227f, -0.10852431171f, 0.414582623934f), RightPalm = new float3(0.312211880868f, 1.36427144859f, -0.464585498016f), LeftPalm = new float3(-0.216759480465f, 1.38130167056f, -0.343141116873f), RightClavicleMotion = new quaternion(0.0196295320889f, -0.176350801577f, -0.0445016922558f, 0.983124954235f), LeftClavicleMotion = new quaternion(-0.00941017637342f, 0.229128397999f, 0.019438205097f, 0.973156607126f) }; // raw748
                case 17: return new SourceKey { T = 0.159482758621f, RightElbow = new float3(0.284145627673f, -0.159337155482f, 0.0900398543874f), LeftElbow = new float3(-0.231430780798f, -0.164933267421f, 0.182950958505f), RightArmReach = new float3(0.173884369865f, -0.130072239626f, 0.366573708797f), LeftArmReach = new float3(-0.0738993231035f, -0.0918999221137f, 0.426538567421f), RightPalm = new float3(0.321240619985f, 1.3955283514f, -0.429109264843f), LeftPalm = new float3(-0.220653688293f, 1.41334129067f, -0.309310592529f), RightClavicleMotion = new quaternion(0.0127960769178f, -0.181469482364f, -0.0304667907119f, 0.982841219145f), LeftClavicleMotion = new quaternion(-0.0161180393704f, 0.233828325559f, 0.00580265455457f, 0.972126973277f) }; // raw750
                case 18: return new SourceKey { T = 0.168103448276f, RightElbow = new float3(0.289332532937f, -0.133559101233f, 0.112618355888f), LeftElbow = new float3(-0.235526204286f, -0.14403460528f, 0.194976105709f), RightArmReach = new float3(0.182022637591f, -0.105606547454f, 0.390445989513f), LeftArmReach = new float3(-0.0946602449229f, -0.0756915860918f, 0.449870134923f), RightPalm = new float3(0.338952537999f, 1.45363807787f, -0.359511161309f), LeftPalm = new float3(-0.230952711562f, 1.46664249318f, -0.24292871695f), RightClavicleMotion = new quaternion(-0.00110443131784f, -0.190268736373f, -0.00259106035592f, 0.981728004386f), LeftClavicleMotion = new quaternion(-0.0325021396862f, 0.244574637955f, -0.0265402690703f, 0.968722081664f) }; // raw754
                case 19: return new SourceKey { T = 0.174568965517f, RightElbow = new float3(0.290074138711f, -0.119870690851f, 0.125388411533f), LeftElbow = new float3(-0.237728414195f, -0.131163998605f, 0.201284497106f), RightArmReach = new float3(0.19112567107f, -0.0989196561263f, 0.406911426228f), LeftArmReach = new float3(-0.111272779264f, -0.0747332517513f, 0.466443875804f), RightPalm = new float3(0.353281957869f, 1.4878059612f, -0.308959020458f), LeftPalm = new float3(-0.239524336059f, 1.49591639266f, -0.19527752587f), RightClavicleMotion = new quaternion(-0.00954801110824f, -0.198941187276f, 0.0135722376886f, 0.97987092714f), LeftClavicleMotion = new quaternion(-0.043280090784f, 0.254222971567f, -0.0460130866324f, 0.965080468317f) }; // raw757
                case 20: return new SourceKey { T = 0.185344827586f, RightElbow = new float3(0.288163920069f, -0.102757888084f, 0.143654494632f), LeftElbow = new float3(-0.238804511595f, -0.115902397803f, 0.209220653011f), RightArmReach = new float3(0.21011651887f, -0.107715496867f, 0.432391361328f), LeftArmReach = new float3(-0.137478875401f, -0.0878656092147f, 0.489277802257f), RightPalm = new float3(0.378886087178f, 1.51918324224f, -0.227886208954f), LeftPalm = new float3(-0.254023488094f, 1.52004004909f, -0.123495988156f), RightClavicleMotion = new quaternion(-0.0236774070353f, -0.215588298303f, 0.0388974635437f, 0.975421987327f), LeftClavicleMotion = new quaternion(-0.0538175451852f, 0.263295036465f, -0.0642683172129f, 0.961066584065f) }; // raw762
                case 21: return new SourceKey { T = 0.196120689655f, RightElbow = new float3(0.28499757585f, -0.0918218252851f, 0.156778111934f), LeftElbow = new float3(-0.242567812037f, -0.11204819392f, 0.206978986913f), RightArmReach = new float3(0.228709510308f, -0.1204307396f, 0.449178755927f), LeftArmReach = new float3(-0.161783938202f, -0.109401672902f, 0.494992727145f), RightPalm = new float3(0.405644071071f, 1.53041683602f, -0.15544661265f), LeftPalm = new float3(-0.268185939923f, 1.52160972181f, -0.0657201900695f), RightClavicleMotion = new quaternion(-0.0327489025786f, -0.228433943372f, 0.0536683282598f, 0.971527227327f), LeftClavicleMotion = new quaternion(-0.0570896459968f, 0.259680260078f, -0.0725161897497f, 0.961274329768f) }; // raw767
                case 22: return new SourceKey { T = 0.202586206897f, RightElbow = new float3(0.284520892768f, -0.0838527142612f, 0.162021066872f), LeftElbow = new float3(-0.249200188325f, -0.112920695995f, 0.198450056124f), RightArmReach = new float3(0.240583085028f, -0.122870796702f, 0.455333206413f), LeftArmReach = new float3(-0.172185533776f, -0.117158959698f, 0.487475544643f), RightPalm = new float3(0.423653640282f, 1.53096921814f, -0.115643324022f), LeftPalm = new float3(-0.272959236076f, 1.51521976323f, -0.0407918463147f), RightClavicleMotion = new quaternion(-0.036163372551f, -0.233700516453f, 0.0588834463661f, 0.969849998113f), LeftClavicleMotion = new quaternion(-0.0551848978282f, 0.252483491494f, -0.0716606263658f, 0.963364660034f) }; // raw770
                case 23: return new SourceKey { T = 0.209051724138f, RightElbow = new float3(0.285974208044f, -0.0733615358619f, 0.164532913456f), LeftElbow = new float3(-0.259905399784f, -0.115353427168f, 0.182693766244f), RightArmReach = new float3(0.252605964967f, -0.12143378567f, 0.457893735756f), LeftArmReach = new float3(-0.18050384089f, -0.117663929421f, 0.471094541091f), RightPalm = new float3(0.443402880059f, 1.52607383283f, -0.0788186147032f), LeftPalm = new float3(-0.275962136094f, 1.50709785136f, -0.0246953981277f), RightClavicleMotion = new quaternion(-0.0383029132573f, -0.236684148294f, 0.0621552270955f, 0.968839629932f), LeftClavicleMotion = new quaternion(-0.0505485243863f, 0.240826434664f, -0.0667334339543f, 0.966950941797f) }; // raw773
                case 24: return new SourceKey { T = 0.215517241379f, RightElbow = new float3(0.289647929244f, -0.063477400552f, 0.162200304945f), LeftElbow = new float3(-0.273288482709f, -0.117105313148f, 0.160729565021f), RightArmReach = new float3(0.261002060041f, -0.114457487459f, 0.455569352093f), LeftArmReach = new float3(-0.186105651034f, -0.108210068955f, 0.446745266338f), RightPalm = new float3(0.461120139454f, 1.51970825805f, -0.0459820593951f), LeftPalm = new float3(-0.27760892993f, 1.50220839398f, -0.0169250620643f), RightClavicleMotion = new quaternion(-0.0411155613863f, -0.234746037388f, 0.0678732371166f, 0.968812175928f), LeftClavicleMotion = new quaternion(-0.0440406523146f, 0.223123011519f, -0.0596089416548f, 0.971968783835f) }; // raw776
                case 25: return new SourceKey { T = 0.224137931034f, RightElbow = new float3(0.298051245219f, -0.0544296690558f, 0.149790215204f), LeftElbow = new float3(-0.290730578679f, -0.11666816617f, 0.126879911114f), RightArmReach = new float3(0.266911853649f, -0.0998081000265f, 0.443824378531f), LeftArmReach = new float3(-0.188959349481f, -0.0844820091123f, 0.406328691947f), RightPalm = new float3(0.480161181139f, 1.50697924555f, -0.0105363801388f), LeftPalm = new float3(-0.278556568698f, 1.49742446441f, -0.0160571219494f), RightClavicleMotion = new quaternion(-0.0434797080977f, -0.223466093918f, 0.0753459825255f, 0.970822024251f), LeftClavicleMotion = new quaternion(-0.0345196071291f, 0.191305147157f, -0.0496193085468f, 0.979667628134f) }; // raw780
                case 26: return new SourceKey { T = 0.23275862069f, RightElbow = new float3(0.310046855215f, -0.0410731613259f, 0.128133466397f), LeftElbow = new float3(-0.308647858737f, -0.0992100011486f, 0.095541180596f), RightArmReach = new float3(0.267345540117f, -0.0748832429873f, 0.422273618322f), LeftArmReach = new float3(-0.190491066718f, -0.0473748025011f, 0.365424558352f), RightPalm = new float3(0.49496837156f, 1.49292989039f, 0.0131565767491f), LeftPalm = new float3(-0.278760685968f, 1.49469930316f, -0.0186844423342f), RightClavicleMotion = new quaternion(-0.0462388112784f, -0.205538576521f, 0.0859337053138f, 0.97377166943f), LeftClavicleMotion = new quaternion(-0.0236490442513f, 0.154967554145f, -0.0346167566491f, 0.987029614565f) }; // raw784
                case 27: return new SourceKey { T = 0.241379310345f, RightElbow = new float3(0.321775109287f, -0.021802629583f, 0.101092366712f), LeftElbow = new float3(-0.324566827742f, -0.0704658444717f, 0.0626512674487f), RightArmReach = new float3(0.258951250646f, -0.0340391254677f, 0.393305275157f), LeftArmReach = new float3(-0.192022976024f, -0.0131577099887f, 0.32463000323f), RightPalm = new float3(0.501492810102f, 1.48800083708f, 0.0246914859771f), LeftPalm = new float3(-0.279200362844f, 1.4930193559f, -0.0211524075239f), RightClavicleMotion = new quaternion(-0.0495292542848f, -0.183663543336f, 0.0997625800557f, 0.976658580795f), LeftClavicleMotion = new quaternion(-0.0221097495884f, 0.113232973269f, -0.0459910586215f, 0.992257161861f) }; // raw788
                case 28: return new SourceKey { T = 0.25f, RightElbow = new float3(0.331172529598f, -0.00173481663781f, 0.067498061244f), LeftElbow = new float3(-0.335776496782f, -0.0293962244834f, 0.0249849637951f), RightArmReach = new float3(0.245921981982f, 0.00224189637469f, 0.354206070886f), LeftArmReach = new float3(-0.194224905693f, 0.0135428551744f, 0.284993300981f), RightPalm = new float3(0.501282331202f, 1.48661867581f, 0.0233537138894f), LeftPalm = new float3(-0.27908613702f, 1.49105803466f, -0.0225683473253f), RightClavicleMotion = new quaternion(-0.0588228826925f, -0.16283904464f, 0.128356390436f, 0.976497798793f), LeftClavicleMotion = new quaternion(-0.0230856123444f, 0.0736953841588f, -0.0680035993235f, 0.994691688583f) }; // raw792
                case 29: return new SourceKey { T = 0.256465517241f, RightElbow = new float3(0.335876325087f, 0.00413738967206f, 0.0374729031937f), LeftElbow = new float3(-0.33786720616f, -0.0020892509544f, -0.00869645060411f), RightArmReach = new float3(0.237463851391f, 0.0109718336094f, 0.319879043894f), LeftArmReach = new float3(-0.194946237436f, 0.0225449304148f, 0.252936320117f), RightPalm = new float3(0.501027869445f, 1.48256523029f, 0.0174727619441f), LeftPalm = new float3(-0.278765421778f, 1.48945965415f, -0.0241140900032f), RightClavicleMotion = new quaternion(-0.0619519582103f, -0.139443514864f, 0.146424059211f, 0.977382962774f), LeftClavicleMotion = new quaternion(-0.022545419069f, 0.0466278706829f, -0.0817337909364f, 0.995307557077f) }; // raw795
                default: return HighArmPrelude(HighArmPreludeCount-1);
            }
        }

        private static SourceKey HighArmSource(float time)
        {
            // Preserve the canonical captured endpoint bit-for-bit, including its authored float literals.
            if (time <= 0f) return HighKey(0);
            if (time >= HighHandPlant) return HighSource(time, true);
            int i = 0;
            for (; i < HighArmPreludeCount - 2 && time > HighArmPrelude(i + 1).T; i++) { }
            var a = HighArmPrelude(i); var b = HighArmPrelude(i + 1);
            float u = math.saturate((time - a.T) / math.max(b.T - a.T, 1e-6f));
            if (u <= 0f) return a;
            if (u >= 1f) return b;
            // Adaptive measured arm-only reduction was verified with linear vectors and shortest-arc
            // quaternion interpolation. It does not add body knots or invent interpolated body poses.
            return new SourceKey
            {
                T = time,
                RightElbow = math.lerp(a.RightElbow,b.RightElbow,u), LeftElbow = math.lerp(a.LeftElbow,b.LeftElbow,u),
                RightArmReach = math.lerp(a.RightArmReach,b.RightArmReach,u), LeftArmReach = math.lerp(a.LeftArmReach,b.LeftArmReach,u),
                RightPalm = math.lerp(a.RightPalm,b.RightPalm,u), LeftPalm = math.lerp(a.LeftPalm,b.LeftPalm,u),
                RightClavicleMotion = math.slerp(a.RightClavicleMotion,b.RightClavicleMotion,u),
                LeftClavicleMotion = math.slerp(a.LeftClavicleMotion,b.LeftClavicleMotion,u)
            };
        }

        private static SourceKey HighSource(float t, bool handApex = false)
        {
            var a = HighKey(0); var b = HighKey(KeyCount - 1);
            for (int i = 0; i < KeyCount; i++)
            {
                var sample = HighKey(i);
                if (sample.T <= t && sample.T >= a.T) a = sample;
                if (sample.T >= t && sample.T <= b.T) b = sample;
            }
            // Raw780 includes a preparatory bounce that the body omits; the hand channel keeps its
            // measured reach apex. Raw806/808 preserve floor departure instead of interpolating airborne soles.
            for (int i = 0; i < HighBoundaryCount; i++)
            {
                var sample = HighBoundary(i);
                if (!handApex && math.abs(sample.T - HighHandApex) < 1e-6f) continue;
                if (sample.T <= t && sample.T >= a.T) a = sample;
                if (sample.T >= t && sample.T <= b.T) b = sample;
            }
            return Interpolate(a, b, b.T > a.T ? math.saturate((t - a.T) / (b.T - a.T)) : 0f, t);
        }

        private static float ClockKnot(in UHPAMantlePlan p, int index)
        {
            if (index <= 0) return 0f;
            if (index == 1) return CanonicalClock(p,p.FirstHandContactTime);
            if (index == 2) return CanonicalClock(p,p.Times.HandPlant);
            if (index == 3) return CanonicalClock(p,p.Times.LeadOn);
            if (index == 4) return CanonicalClock(p,p.WeightTransferTime > 0f ? p.WeightTransferTime
                : math.lerp(p.Times.LeadOn, p.Times.TrailOn, .4f));
            if (index == 5) return CanonicalClock(p,p.Times.TrailOn);
            if (index == 6) return CanonicalClock(p,RecenterOff(p));
            return CanonicalClock(p,index == 7 ? RecenterOn(p) : 1f);
        }
        private static float FinalClockKnot(in UHPAMantlePlan p,int index)
        {
            if(index<=0) return 0f;
            if(index==1) return p.FirstHandContactTime;
            if(index==2) return p.Times.HandPlant;
            if(index==3) return p.Times.LeadOn;
            if(index==4) return p.WeightTransferTime;
            if(index==5) return p.Times.TrailOn;
            if(index==6) return RecenterOff(p);
            return index==7?RecenterOn(p):1f;
        }
        private static float SourceKnot(int index, bool high)
        {
            if (index <= 0) return high ? 0f : LowSourceStart;
            if (index == 1) return high ? HighFirstHandContact : FirstHandContact;
            if (index == 2) return high ? HighHandPlant : HandPlant;
            if (index == 3) return high ? HighLeadOn : LeadOn;
            if (index == 4) return high ? 239f / 464f : 165f / 420f;
            if (index == 5) return high ? HighTrailOn : TrailOn;
            if (index == 6) return high ? HighRecenterOff : LeadRecenterOff;
            return index == 7 ? (high ? HighRecenterOn : LeadRecenterOn) : 1f;
        }
        private static float ClockSlope(in UHPAMantlePlan p, int index, bool high)
        {
            int a = math.max(0, index - 1), b = math.min(8, index + 1);
            // Recorded walking retains its physical source rate up to FIRST touch, including the
            // outgoing derivative. Climb-duration changes cannot slow it into a contact pause.
            if (index <= 1)
                return (SourceKnot(1, high)-SourceKnot(0,high))/ClockKnot(p,1);
            if (index == 8)
                return (SourceKnot(b, high) - SourceKnot(a, high)) / (ClockKnot(p, b) - ClockKnot(p, a));
            // Retiming hypothesis: source phase settles instantaneously at hand contact. Zero is
            // invariant under independent post-contact time scaling; the hips keep their own C1 velocity.
            if (index == 2) return 0f;
            return Tangent(ClockKnot(p, a), SourceKnot(a, high), ClockKnot(p, index), SourceKnot(index, high),
                ClockKnot(p, b), SourceKnot(b, high));
        }
        private static float SourceTime(in UHPAMantlePlan p, float t, bool high)
        {
            if (t <= 0f) return SourceKnot(0,high);
            if (t == p.FirstHandContactTime) return SourceKnot(1,high);
            if (t <= p.FirstHandContactTime)
                return math.lerp(SourceKnot(0,high),SourceKnot(1,high),
                    math.saturate(CanonicalClock(p,t)/ClockKnot(p,1)));
            // Once event construction is complete, exact captured events in a pure clip must return
            // their authored source fraction. Inverse/cubic round trips can differ by an ULP between
            // Mono and Burst; a printed frame number can hide that error near arm-reach tangency.
            float blend = Blend(p);
            if (p.LeadCrossTime > 0f && p.TrailCrossTime > 0f
                && (high ? blend == 1f : blend == 0f))
            {
                if (t == p.Times.HandPlant) return high ? HighHandPlant : HandPlant;
                if (t == p.Times.LeadOff) return high ? HighLeadOff : LeadOff;
                if (t == p.Times.TrailOff) return high ? HighTrailOff : LowTrailOff(p);
                if (t == p.Times.LeadOn) return high ? HighLeadOn : LeadOn;
                if (t == p.Times.TrailOn) return high ? HighTrailOn : TrailOn;
                if (t == p.Times.LeftRelease) return high ? HighLeftRelease : LeftRelease;
                if (t == p.Times.RightRelease) return high ? HighRightRelease : RightRelease;
                if (t == p.HandApexTime) return high ? HighHandApex : 30f / 420f;
                if (t == p.LeadRiseTime) return high ? 179f / 464f : LowLeadRise(p);
                if (t == p.TrailRiseTime) return high ? 239f / 464f : LowTrailRise(p);
                if (t == p.LeadCrossTime) return high ? math.lerp(HighLeadOff,HighLeadOn,.8f) : LowLeadCross(p);
                if (t == p.TrailCrossTime) return math.lerp(high ? HighTrailOff : LowTrailOff(p), high ? HighTrailOn : TrailOn, .8f);
                if (t == RecenterOff(p)) return high ? HighRecenterOff : LeadRecenterOff;
                if (t == RecenterOn(p)) return high ? HighRecenterOn : LeadRecenterOn;
            }
            t=CanonicalClock(p,t);
            int i = 0;
            for (; i < 7 && t > ClockKnot(p, i + 1); i++) { }
            float begin = ClockKnot(p, i), end = ClockKnot(p, i + 1);
            return Hermite(SourceKnot(i, high), SourceKnot(i + 1, high), ClockSlope(p, i, high),
                ClockSlope(p, i + 1, high), math.saturate((t - begin) / (end - begin)), end - begin);
        }
        /// <summary>Plan time of a measured key, preserving its source phase within blended contact events.</summary>
        public static float ReferenceKeyTime(in UHPAMantlePlan p, int index, bool high = false)
            => PlanTime(p, high ? HighKey(index).T : Key(index).T, high);
        /// <summary>Height weight between the two measured box references.</summary>
        public static float ReferenceBlend(in UHPAMantlePlan p) => Blend(p);
        public static float SourceLowFrame(in UHPAMantlePlan p, float t) => 540f + 420f * SourceTime(p, t, false);
        public static float SourceHighFrame(in UHPAMantlePlan p, float t) => 676f + 464f * SourceTime(p, t, true);
        /// <summary>Approach, hands, lead rise/plant, transfer, trail rise/clear/plant, recenter, stand.</summary>
        public static float SemanticKeyTime(in UHPAMantlePlan p, int index)
        {
            if (index <= 0) return 0f;
            if (index >= 9) return 1f;
            if (index == 1) return p.Times.HandPlant;
            if (index == 3) return p.Times.LeadOn;
            if (index == 7) return p.Times.TrailOn;
            int highIndex = index == 4 || index == 5 ? 5 : index;
            return math.lerp(PlanTime(p, Key(index).T, false), PlanTime(p, HighKey(highIndex).T, true), Blend(p));
        }
        private static float PlanTime(in UHPAMantlePlan p, float t, bool high)
        {
            // Invert only the monotone scalar clip clock during plan construction; no pose search.
            for (int k = 0; k <= 8; k++)
                if (math.abs(t - SourceKnot(k, high)) < 1e-7f) return FinalClockKnot(p,k);
            float low = 0f, highTime = 1f;
            for (int i = 0; i < 24; i++)
            {
                float mid = (low + highTime) * .5f;
                if (SourceTime(p, mid, high) < t) low = mid; else highTime = mid;
            }
            return t <= SourceKnot(0,high) ? 0f : t >= 1f ? 1f : (low + highTime) * .5f;
        }
        private static float SourceProgress(in UHPAMantlePlan p, float t)
            => math.lerp(SourceTime(p, t, false), SourceTime(p, t, true), Blend(p));

        /// <summary>Capture-envelope hypothesis tied to recorded source phase, so duration changes
        /// preserve the entire walking pose before FIRST contact. Virtual/native chains share it.</summary>
        public static float EntryBlend(in UHPAMantlePlan p, float time)
        {
            if(time<=0f) return 0f;
            if(time>=p.Times.HandPlant) return 1f;
            float low=(SourceTime(p,time,false)-LowSourceStart)/(HandPlant-LowSourceStart);
            float high=SourceTime(p,time,true)/HighHandPlant;
            return math.lerp(Smooth(low),Smooth(high),Blend(p));
        }

        /// <summary>Retarget envelope hypothesis: inherit body displacement over the measured
        /// floor release to first lift key, keeping the calibrated floor departure exactly anchored.</summary>
        public static float FreeFootBodyOffsetBlend(in UHPAMantlePlan p,float time,bool left)
        {
            float off=left?p.Times.TrailOff:p.Times.LeadOff,rise=left?p.TrailRiseTime:p.LeadRiseTime;
            if(time<=off) return 0f;if(time>=rise) return 1f;
            float first=SourceProgress(p,off),last=SourceProgress(p,rise);
            return Smooth((SourceProgress(p,time)-first)/(last-first));
        }

        private static float RawSourceSwingProgress(in UHPAMantlePlan p, float t, bool left)
            => math.lerp(math.saturate((SourceTime(p, t, false) - (left ? LowTrailOff(p) : LeadOff))
                    / ((left ? TrailOn : LeadOn) - (left ? LowTrailOff(p) : LeadOff))),
                math.saturate((SourceTime(p, t, true) - (left ? HighTrailOff : HighLeadOff))
                    / ((left ? HighTrailOn : HighLeadOn) - (left ? HighTrailOff : HighLeadOff))), Blend(p));

        /// <summary>Composite source swing normalized at this plan's actual blended departure and
        /// touchdown. It keeps the source-clock shape while making endpoint warps exactly 0 and 1.</summary>
        public static float SourceSwingProgress(in UHPAMantlePlan p, float t, bool left)
        {
            float off=left?p.Times.TrailOff:p.Times.LeadOff,on=left?p.Times.TrailOn:p.Times.LeadOn;
            if(t<=off) return 0f;if(t>=on) return 1f;
            float first=RawSourceSwingProgress(p,off,left),last=RawSourceSwingProgress(p,on,left);
            return last>first?math.saturate((RawSourceSwingProgress(p,t,left)-first)/(last-first)):0f;
        }

        /// <summary>Retarget hypothesis (lead decision 2026-11-10): HOLD's hands-free crouch is folded
        /// ~85 degrees with the head below the shoulders. Once the last hand has released, the recorded
        /// trunk rotations are reduced by <see cref="TorsoOpenFraction"/> so the chest stays open.</summary>
        public const float TorsoOpenFraction=.5f;
        /// <summary>Approach palm clearance above the plant height (leg lengths) reached over the last
        /// <see cref="ApproachPalmRamp"/> of horizontal travel; see ReferenceMantleFrame.</summary>
        public const float ApproachPalmClearance=.07f, ApproachPalmRamp=.05f;
        private static SourceKey Source(in UHPAMantlePlan p, float t)
        {
            var key=Interpolate(LowBodySource(p,SourceTime(p, t, false)), HighSource(SourceTime(p, t, true)), Blend(p), t);
            float span=.06f;
            float open=TorsoOpenFraction*(1f-LowerReferenceBlend(p))*Smooth(math.saturate((t-p.Times.LeftRelease)/span));
            if(open>0f)
            {
                key.PelvisRotation=math.slerp(key.PelvisRotation,quaternion.identity,open);
                key.SpineRotation=math.slerp(key.SpineRotation,quaternion.identity,open);
                key.ChestRotation=math.slerp(key.ChestRotation,quaternion.identity,open);
                key.Pitch*=1f-open;key.Pelvis*=1f-open;
            }
            return key;
        }
        private static void AddTime(ref FixedList512Bytes<float> times, float t)
        {
            int at = 0;
            while (at < times.Length && times[at] < t - 1e-6f) at++;
            if (at < times.Length && math.abs(times[at] - t) < 1e-6f)
            {
                times[at] = t;
                return;
            }
            times.Add(t);
            for (int i = times.Length - 1; i > at; i--) times[i] = times[i - 1];
            times[at] = t;
        }
        // Every anatomical channel samples the same nonuniform source clock. Independent swing
        // remapping would combine a recorded leg with a torso from another frame.
        private static SourceKey LimbSource(in UHPAMantlePlan p, float t, bool left) => Source(p, t);

        private static float3 FloorLaunch(in UHPAMantlePlan plan, bool left)
        {
            float3 high=left?HighSource(HighTrailOff).LeftSole:HighSource(HighLeadOff).RightSole;
            var low=LowBodySource(plan,left?LowTrailOff(plan):LeadOff);
            float3 point=math.lerp(left?low.LeftSole:low.RightSole,high,Blend(plan));
            point.y=0f;return point;
        }

        /// <summary>Contact-arc blending starts at the measured foot-rise pose, ending at the adapted
        /// 80% crossing sample. Before that the free leg keeps recorded joint directions and actual lengths.</summary>
        public static float FreeFootContactBlend(float t, bool left)
        {
            float off = left ? TrailOff : LeadOff, on = left ? TrailOn : LeadOn;
            float u = math.saturate((t - off) / (on - off));
            float originalOff = left ? TrailOff : 30f / 420f;
            float rise = left ? Key(5).T : Key(2).T;
            float begin = (rise - originalOff) / (on - originalOff);
            return Smooth((u - begin) / (.8f - begin));
        }

        /// <summary>Source-swing crossing through the shared clock: I1 measured toe-face proxy,
        /// otherwise the existing adapted 80% crossing.</summary>
        public static float FreeFootCrossingTime(in UHPAMantlePlan p, bool left)
        {
            float cached = left ? p.TrailCrossTime : p.LeadCrossTime;
            if (cached > 0f) return cached;
            float low = left ? math.lerp(LowTrailOff(p),TrailOn,.8f) : LowLeadCross(p);
            float high = math.lerp(left ? HighTrailOff : HighLeadOff, left ? HighTrailOn : HighLeadOn, .8f);
            return math.lerp(PlanTime(p, low, false), PlanTime(p, high, true), Blend(p));
        }

        public static float FreeFootContactBlend(in UHPAMantlePlan p, float t, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff, on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float u = math.saturate((t - off) / (on - off));
            float lowOff = left ? LowTrailOff(p) : 30f / 420f, lowOn = left ? TrailOn : LeadOn;
            float lowRise = left ? LowTrailRise(p) : LowLeadRise(p);
            float highOff = left ? HighTrailOff : HighLeadOff, highOn = left ? HighTrailOn : HighLeadOn;
            float highRise = left ? 239f / 464f : 179f / 464f; // measured I15 f915 trail lift / f855 lead near-top pose.
            // Rise is a measured source pose, so locate it in the same nonuniform plan clock before
            // blending toward the adapted crossing. Source phase fractions are not elapsed fractions.
            float rise = left ? p.TrailRiseTime : p.LeadRiseTime;
            if (rise <= 0f) rise = math.lerp(PlanTime(p, lowRise, false), PlanTime(p, highRise, true), Blend(p));
            return Smooth((t - rise) / math.max(FreeFootCrossingTime(p, left) - rise, 1e-6f));
        }

        /// <summary>Reachable free ankle at fixed reference depth/lateral position. Only its height adapts
        /// to measured segment/flexion bounds; the box-frame trajectory cannot be pulled through the face.</summary>
        public static float3 FreeAnkle(in UHPALimbData leg, float3 joint, float3 ankle, float margin)
        {
            float horizontal2 = math.lengthsq((ankle - joint).xz);
            float a = leg.UpperLength, b = leg.LowerLength;
            float near = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.y))) + margin;
            float far = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.x))) - margin;
            float vertical = math.sqrt(math.max(0f, far*far - horizontal2));
            ankle.y = math.clamp(ankle.y, joint.y - vertical, joint.y + vertical);
            if (horizontal2 < near*near && ankle.y <= joint.y)
                ankle.y = math.min(ankle.y, joint.y - math.sqrt(near*near - horizontal2));
            return ankle;
        }

        /// <summary>Closest point in the physical joint annulus and calibrated floor half-plane,
        /// retaining the ledge depth. False means that fixed depth/floor has no feasible point.</summary>
        public static bool TryProjectFreeAnkle(in UHPAMantlePlan p,float t,in UHPALimbData leg,
            bool left,float3 joint,float3 ankle,quaternion rotation,float footLength,out float3 projected)
        {
            projected=ankle;
            float margin=ContactMargin*p.ReferenceLegLength;
            float a=leg.UpperLength,b=leg.LowerLength;
            float near=math.sqrt(math.max(0f,a*a+b*b+2f*a*b*math.cos(leg.FlexionLimitsRadians.y)))+margin;
            float far=math.sqrt(math.max(0f,a*a+b*b+2f*a*b*math.cos(leg.FlexionLimitsRadians.x)))-margin;
            float3 delta=ankle-joint;
            float depth=math.dot(delta,p.Into),depthSquared=depth*depth;
            if(far<near||depthSquared>far*far) return false;
            float inner=math.sqrt(math.max(0f,near*near-depthSquared));
            float outer=math.sqrt(math.max(0f,far*far-depthSquared));
            quaternion sole=math.mul(rotation,math.inverse(leg.EndRotationInRoot));
            float bottom=float.MaxValue;
            for(int i=0;i<4;i++) bottom=math.min(bottom,math.rotate(sole,FootClearance.SoleOffset(leg,footLength,i)).y);
            // The same calibrated support plane rises over the already-authored flattening arc.
            // At edge crossing the entire shoe must satisfy the real top, not the distant ground.
            float supportBlend=FreeFootContactBlend(p,t,left);
            float crossing=SourceSwingProgress(p,FreeFootCrossingTime(p,left),left);
            float finish=math.saturate((SourceSwingProgress(p,t,left)-crossing)/math.max(1f-crossing,1e-6f));
            float clearance=FlatSoleClearance*p.ReferenceLegLength*(1f-finish);
            float floor=p.EdgePoint.y-p.Height*(1f-supportBlend)+clearance*supportBlend-bottom-joint.y;
            if(floor>outer) return false;
            float2 raw=new float2(math.dot(delta,p.Right),delta.y);
            float rawSquared=math.lengthsq(raw),innerSquared=inner*inner,outerSquared=outer*outer;
            if(raw.y>=floor&&rawSquared>=innerSquared&&rawSquared<=outerSquared) return true;

            // First project onto the half-plane. If it is already in the annulus this is also the
            // joint-domain nearest point. Otherwise the nearest circle is determined by that region.
            float2 point=new float2(raw.x,math.max(raw.y,floor));
            float squared=math.lengthsq(point);
            if(squared<innerSquared||squared>outerSquared)
            {
                float radius=squared<innerSquared?inner:outer;
                float3 reference=ReferenceLegReach(p,t,leg,left);
                float2 fallback=math.normalizesafe(new float2(math.dot(reference,p.Right),reference.y),
                    new float2(left?-1f:1f,0f));
                float2 direction=math.normalizesafe(raw,fallback);
                point=direction*radius;
                if(point.y<floor)
                {
                    // Exact circle/half-plane intersection. Clipping Y after a radius projection
                    // would collapse or stretch the leg; solve X and Y together on the same circle.
                    // A mathematically zero lateral coordinate can acquire a signed rounding residue
                    // after yaw/translation. Classify that geometric tie with the IEEE-754 gamma_8
                    // bound for three subtractions, three products and two additions; this changes
                    // neither circle radius nor floor bound. The captured branch resolves the tie.
                    const float unitRoundoff=5.9604644775390625e-8f;
                    const float gamma8=8f*unitRoundoff/(1f-8f*unitRoundoff);
                    float lateralRoundoff=gamma8*math.dot(math.abs(ankle)+math.abs(joint),math.abs(p.Right));
                    float lateral=math.abs(raw.x)>lateralRoundoff?raw.x:fallback.x;
                    float sign=lateral!=0f?math.sign(lateral):(left?-1f:1f);
                    point=new float2(sign*math.sqrt(math.max(0f,radius*radius-floor*floor)),floor);
                }
            }
            projected=joint+p.Right*point.x+new float3(0,point.y,0)+p.Into*depth;
            return true;
        }

        /// <summary>Keep the measured, endpoint-anchored goal unless the physical joint/floor bounds
        /// require its nearest admissible correction. No full source-FK radius is imposed in flight.</summary>
        public static float3 ReferenceFreeAnkle(in UHPAMantlePlan p,float t,in UHPALimbData leg,
            bool left,float3 joint,float3 ankle,quaternion rotation,float footLength)
            => TryProjectFreeAnkle(p,t,leg,left,joint,ankle,rotation,footLength,out var projected)?projected:ankle;

        public static quaternion CapturedFootRotation(in UHPAMantlePlan p, float time, in UHPALimbData leg, bool left)
        {
            var key = Source(p, time);
            return math.mul(p.Rotation, math.mul(left ? key.LeftFootRotation : key.RightFootRotation, leg.EndRotationInRoot));
        }

        private static quaternion FlatReferenceFootRotation(in UHPAMantlePlan p, float time,
            in UHPALimbData leg, in UHPAGaitSettings s, bool left, float footLength)
        {
            quaternion captured = CapturedFootRotation(p, time, leg, left);
            quaternion flat = GaitMath.FootRotation(p.Rotation, leg, p.TopNormal, s);
            float3 axis = FootClearance.SoleOffset(leg, footLength, 1) - FootClearance.SoleOffset(leg, footLength, 0);
            float3 reference = math.rotate(math.mul(flat, math.inverse(leg.EndRotationInRoot)), axis);
            float3 desired = math.rotate(math.mul(captured, math.inverse(leg.EndRotationInRoot)), axis);
            reference = math.normalizesafe(reference - p.TopNormal * math.dot(reference,p.TopNormal),p.Into);
            desired = math.normalizesafe(desired - p.TopNormal * math.dot(desired,p.TopNormal),reference);
            float angle = math.atan2(math.dot(p.TopNormal,math.cross(reference,desired)),math.dot(reference,desired));
            return math.mul(quaternion.AxisAngle(p.TopNormal,angle),flat);
        }

        /// <summary>Captured global foot delta in flight; flat contacts retain the captured toe heading.
        /// Recenter endpoint warping preserves its measured angular waveform and the final gait stance.</summary>
        public static quaternion ReferenceFootRotation(in UHPAMantlePlan p, float time, in UHPALimbData leg,
            in UHPAGaitSettings s, bool left, float footLength)
        {
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            quaternion full = CapturedFootRotation(p,time,leg,left);
            quaternion landing = FlatReferenceFootRotation(p,on,leg,s,left,footLength);
            if (time < on)
            {
                float blend = FreeFootContactBlend(p,time,left);
                return blend <= 0f ? full : blend >= 1f ? landing : math.slerp(full,landing,blend);
            }
            quaternion neutral = GaitMath.FootRotation(p.Rotation,leg,p.TopNormal,s);
            if (left) return math.slerp(landing,neutral,Smooth((time-on)/math.max(RecenterOn(p)-on,1e-6f)));
            float off = RecenterOff(p), end = RecenterOn(p);
            if (time <= off) return landing;
            if (time >= end) return neutral;
            float u = Smooth((time-off)/(end-off));
            quaternion startCorrection = math.mul(landing,math.inverse(CapturedFootRotation(p,off,leg,false)));
            quaternion endCorrection = math.mul(neutral,math.inverse(CapturedFootRotation(p,end,leg,false)));
            return math.mul(math.slerp(startCorrection,endCorrection,u),full);
        }

        /// <summary>Source floor rotation about the calibrated front support point, with exact floor
        /// support for the actual shoe. Bone ankle offsets and collision geometry use this same rotation.</summary>
        public static float3 FloorReferenceAnkle(in UHPAMantlePlan p, float time, in UHPALimbData leg,
            in UHPAGaitSettings s, bool left, float footLength)
        {
            quaternion neutral = GaitMath.FootRotation(p.Rotation,leg,new float3(0,1,0),s);
            float3 ankle = World(p,FloorLaunch(p,left)*p.ReferenceLegLength) + SoleOffset(leg,neutral);
            // The captured floor stride belongs to the actor's hip width. Retarget its lateral
            // socket offset at measured lift-off, leaving source floor height/depth and toe pivot
            // geometry unchanged. Flight's existing endpoint warp carries this adapted floor anchor.
            float3 i7 = new float3(.094679318852f,-.002295469321f,.003796331959f);
            float3 i1 = new float3(.094723397264f,.002073599991f,-.002651966798f);
            float3 i15 = new float3(.094729268102f,-.001634246708f,.002747678412f);
            float3 sourceSocket = math.lerp(math.lerp(i7,i1,LowerReferenceBlend(p)),i15,Blend(p));
            if(left) sourceSocket=-sourceSocket;
            float off=left?p.Times.TrailOff:p.Times.LeadOff;
            float3 socketDelta=leg.UpperReference-p.ReferenceHipsReference-sourceSocket*p.ReferenceLegLength;
            quaternion pelvis=math.mul(p.Rotation,PelvisRotation(p,off));
            ankle+=p.Right*math.dot(p.Right,math.rotate(pelvis,socketDelta));
            float3 toe = ankle + math.rotate(math.mul(neutral,math.inverse(leg.EndRotationInRoot)),FootClearance.SoleOffset(leg,footLength,1));
            quaternion rotation = CapturedFootRotation(p,time,leg,left);
            ankle = toe + math.rotate(math.mul(rotation,math.inverse(neutral)),ankle-toe);
            quaternion sole = math.mul(rotation,math.inverse(leg.EndRotationInRoot));
            float bottom = float.MaxValue;
            for(int i=0;i<4;i++) bottom=math.min(bottom,math.rotate(sole,FootClearance.SoleOffset(leg,footLength,i)).y);
            ankle.y = math.max(ankle.y,p.EdgePoint.y-p.Height-bottom);
            return ankle;
        }

        /// <summary>I7 measured toe-off, reused for both height references (retarget hypothesis).</summary>
        public static float ToeOffAngle(in UHPAMantlePlan p, float t, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff;
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float start = left ? p.Times.HandPlant : .5f * math.min(p.Times.HandPlant, off);
            float u = math.saturate((t - off) / (on - off));
            float weight = t <= off ? Smooth((t - start) / (off - start)) : 1f - Smooth(SourceSwingProgress(p, t, left)
                    / SourceSwingProgress(p, FreeFootCrossingTime(p, left), left));
            return t >= on ? 0f : math.radians(left ? 16.243f : 15.0784f) * weight;
        }

        /// <summary>Analytic forward support of the calibrated sole and a rounded upper-foot envelope.
        /// Thickness is a hypothesis from ankle/sole height, not a claim of exact mesh collision.</summary>
        private static float FootForwardExtent(in UHPAMantlePlan p, in UHPALimbData leg,
            quaternion rotation, float footLength, float rollAngle)
        {
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float3 ankle = SoleOffset(leg, rotation);
            float3 toe = ankle + math.rotate(sole, FootClearance.SoleOffset(leg, footLength, 1));
            quaternion roll = math.mul(math.mul(p.Rotation, quaternion.RotateX(rollAngle)), math.inverse(p.Rotation));
            float3 min = new float3(float.MaxValue), max = new float3(float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                float3 point = FootClearance.SoleOffset(leg, footLength, i);
                min = math.min(min, point); max = math.max(max, point);
            }
            float width = math.distance(FootClearance.SoleOffset(leg, footLength, 2), FootClearance.SoleOffset(leg, footLength, 3));
            float radius = math.min(width, math.abs(leg.EndReference.y - leg.ContactReference.y)) * .5f;
            float3 inset = math.min(new float3(radius, 0, radius), (max - min) * .5f);
            float extent = 0f;
            for (int i = 0; i < 4; i++)
            {
                float3 point = FootClearance.SoleOffset(leg, footLength, i);
                float3 perimeter = toe + math.rotate(roll, ankle + math.rotate(sole, point) - toe);
                extent = math.max(extent, math.dot(perimeter, p.Into));
                float3 centre = new float3(math.clamp(point.x, min.x + inset.x, max.x - inset.x),
                    point.y + radius, math.clamp(point.z, min.z + inset.z, max.z - inset.z));
                centre = toe + math.rotate(roll, ankle + math.rotate(sole, centre) - toe);
                extent = math.max(extent, math.dot(centre, p.Into) + radius);
            }
            return extent;
        }

        /// <summary>Measured full pelvis delta, including source roll/yaw; torso adaptation never rotates it.
        /// The source delta is relative to neutral source frame0 in the mirrored right/up/depth frame.</summary>
        public static quaternion PelvisRotation(in UHPAMantlePlan p, float t)
            => Source(p, t).PelvisRotation;

        private static void GlobalTorso(in UHPAMantlePlan p, float t, float torsoHinge,
            out quaternion pelvis, out quaternion spine, out quaternion chest)
        {
            var source = Source(p, t);
            quaternion hinge = quaternion.RotateX(torsoHinge);
            pelvis = source.PelvisRotation;
            spine = math.mul(hinge, source.SpineRotation);
            chest = math.mul(hinge, source.ChestRotation);
        }

        /// <summary>Recorded global torso deltas collapsed onto the destination's anatomy roles.</summary>
        public static void TorsoOffsets(in UHPAMantlePlan p, float t, bool hasChest,
            out quaternion spineOffset, out quaternion chestOffset)
        {
            GlobalTorso(p, t, Sample(p, t).TorsoHinge, out var pelvis, out var spine, out var chest);
            spineOffset = math.mul(hasChest ? spine : chest, math.inverse(pelvis));
            chestOffset = hasChest ? math.mul(chest, math.inverse(spine)) : quaternion.identity;
        }

        public static quaternion ClavicleMotion(in UHPAMantlePlan p, float time, bool left)
        {
            var key = ArmSource(p, time);
            return left ? key.LeftClavicleMotion : key.RightClavicleMotion;
        }

        /// <summary>Same virtual UpperArm origin emitted as the optional native shoulder target.
        /// Measured local collar motion is applied once after the evaluated chest frame.</summary>
        public static float3 PosedShoulderInRoot(in UHPAMantlePlan p, float time, in UHPABodyData body,
            in UHPALimbData arm, float3 hips, quaternion pelvis, quaternion spine, quaternion chest, float referenceWeight)
        {
            bool left = arm.UpperRole == body.LeftArm.UpperRole;
            float3 chestPoint = hips + math.rotate(pelvis, body.SpineReference - body.HipsReference)
                + math.rotate(spine, body.ChestReference - body.SpineReference);
            bool present = left ? body.HasLeftClavicle : body.HasRightClavicle;
            if (!present) return chestPoint + math.rotate(chest, arm.UpperReference - body.ChestReference);
            float3 pivot = left ? body.LeftClavicleReference : body.RightClavicleReference;
            quaternion captured = ClavicleMotion(p, time, left);
            quaternion motion = referenceWeight <= 0f ? quaternion.identity : referenceWeight >= 1f ? captured
                : math.slerp(quaternion.identity, captured, referenceWeight);
            return chestPoint + math.rotate(chest, pivot - body.ChestReference)
                + math.rotate(math.mul(chest, motion), arm.UpperReference - pivot);
        }

        private static float3 ShoulderInRoot(in UHPAMantlePlan p, in UHPABodyData body, in UHPALimbData arm,
            float3 hips, float t, float torsoHinge)
        {
            GlobalTorso(p, t, torsoHinge, out var pelvis, out var spine, out var chest);
            return PosedShoulderInRoot(p, t, body, arm, hips, pelvis, spine, chest, 1f);
        }

        public static float3 ShoulderInRoot(in UHPAMantlePlan p, float t, in UHPABodyData body,
            in UHPALimbData arm, float3 hips)
            => ShoulderInRoot(p, body, arm, hips, t, Sample(p, t).TorsoHinge);

        private static void AddPose(ref UHPAMantleReferencePoses keys, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s, float t)
        {
            var source = Source(p, t);
            float l = p.ReferenceLegLength;
            float startRest = StandingHipHeight(body, s);
            float startCorrection = startRest - Source(p, 0f).Hips.y * l;
            float endCorrection = startRest - (Source(p, 1f).Hips.y - MeasuredHeight(p)) * l;
            float heightDifference = p.Height - MeasuredHeight(p) * l;
            // Outside the measured height range, a taller box adds pull after the captured floor push.
            // A lower box lowers the pelvis during approach: the hands are already on the lower edge
            // at HandPlant, so delaying that same height delta until transfer would distort the grip.
            float pushEnd=p.Times.LeadOn>p.Times.TrailOff?p.Times.LeadOn:p.Times.TrailOn;
            float rise = heightDifference > 0f ? Smooth((t - p.Times.TrailOff) / (pushEnd - p.Times.TrailOff))
                : EntryBlend(p,t);
            float3 hip = source.Hips * l;
            hip.y += heightDifference * rise + math.lerp(startCorrection, endCorrection, Smooth(SourceProgress(p, t)));
            float initialDepth = p.StartDepth + p.HipsForward;
            hip.z += (initialDepth - Source(p, 0f).Hips.z * l) * (1f - EntryBlend(p,t));
            hip.z += (p.StandDepth + p.HipsForward - Source(p, 1f).Hips.z * l)
                * Smooth((t - p.Times.TrailOn) / (1f - p.Times.TrailOn));
            hip.x -= Source(p, 1f).Hips.x * l * Smooth((t - p.Times.TrailOn) / (1f - p.Times.TrailOn));
            var pose = new UHPAMantleReferencePose
            {
                Time = t, Hips = World(p, hip), Pitch = source.Pitch, PelvisPitch = source.Pelvis,
                RightSole = FootKey(p, body, s, source, t, false), LeftSole = FootKey(p, body, s, source, t, true)
            };
            // Match the measured body's proportions to the fixed contact using an analytic reach sphere,
            // not a posture search. The pose remains inside the same recorded bend and pitch trajectory.
            RetargetBodyCorrespondence(ref pose,p,body,s);
            RetargetHands(ref pose, p, body, s);
            RetargetFreeFoot(ref pose, p, body, s, false);
            RetargetFreeFoot(ref pose, p, body, s, true);
            keys.Add(pose);
        }

        public static float3 ReferenceLegReach(in UHPAMantlePlan p, float time, in UHPALimbData leg, bool left)
        {
            var source=Source(p,time);
            float3 upper=Vector(p,left?source.LeftKnee:source.RightKnee);
            float3 reach=Vector(p,left?source.LeftReach:source.RightReach);
            return math.normalizesafe(upper)*leg.UpperLength+math.normalizesafe(reach-upper)*leg.LowerLength;
        }

        private static float3 CorrespondenceHips(in UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s, bool left)
        {
            var leg=left?body.LeftLeg:body.RightLeg;
            quaternion rotation=ReferenceFootRotation(p,pose.Time,leg,s,left,s.FootLengthHeightFraction*body.Height);
            float off=left?p.Times.TrailOff:p.Times.LeadOff,on=left?p.Times.TrailOn:p.Times.LeadOn;
            // A free-foot clearance/depth correction belongs to its IK goal, not to the pelvis.
            // Preserve the captured bone trajectory here; actual floor and top supports stay anchored.
            float3 ankle=pose.Time>off&&pose.Time<on?RawSwingAnkle(p,body,s,pose.Time,left)
                :(left?pose.LeftSole:pose.RightSole)+SoleOffset(leg,rotation);
            float3 socket=math.rotate(math.mul(p.Rotation,PelvisRotation(p,pose.Time)),leg.UpperReference-body.HipsReference);
            return ankle-ReferenceLegReach(p,pose.Time,leg,left)-socket;
        }

        private static void RetargetBodyCorrespondence(ref UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s)
        {
            // Reference-proportion adaptation hypothesis: fit the leading measured limb to its RAW
            // bone goal, never its future top anchor. Blend the trailing-limb correspondence over
            // measured transfer events (envelope hypothesis), normalize both fits, then recover the
            // approved neutral gait by recenter. No force/COM measurement is inferred.
            float capture=EntryBlend(p,pose.Time);
            float fade=1f-Smooth((pose.Time-p.Times.TrailOn)/math.max(RecenterOn(p)-p.Times.TrailOn,1e-6f));
            float trailing=Smooth((pose.Time-p.WeightTransferTime)/math.max(p.Times.TrailOn-p.WeightTransferTime,1e-6f));
            float3 right=CorrespondenceHips(pose,p,body,s,false);
            float3 left=CorrespondenceHips(pose,p,body,s,true);
            float3 fitted=(right+left*trailing)/(1f+trailing);
            float lower=LowerReferenceBlend(p);
            if(lower>0f)
            {
                // I1 remains supported by its LEFT floor leg until the RIGHT sole lands. A free
                // swing cannot own the body root: transfer onto right top support over the measured
                // first-touch to deepest-load interval, then add left only after its top contact.
                float phase=SourceProgress(p,pose.Time),rightOn=SourceProgress(p,p.Times.LeadOn);
                float ontoRight=Smooth((phase-rightOn)/(SourceProgress(p,p.WeightTransferTime)-rightOn));
                float leftOn=SourceProgress(p,p.Times.TrailOn);
                float leftTop=Smooth((phase-leftOn)/(SourceProgress(p,RecenterOn(p))-leftOn));
                float3 lowerFit=math.lerp(left,(right+left*leftTop)/(1f+leftTop),ontoRight);
                fitted=math.lerp(fitted,lowerFit,lower);
            }
            pose.Hips=math.lerp(pose.Hips,fitted,capture*fade);
        }

        private static bool TryFloorSupportHeight(in UHPAMantlePlan p,float time,in UHPABodyData body,
            in UHPAGaitSettings s,float3 hips,out float height)
        {
            height=hips.y;
            float lower=float.MinValue,upper=float.MaxValue;
            bool supported=false;
            for(int side=0;side<2;side++)
            {
                bool left=side==0;
                if(time>(left?p.Times.TrailOff:p.Times.LeadOff)) continue;
                supported=true;
                var leg=left?body.LeftLeg:body.RightLeg;
                float3 ankle=FloorReferenceAnkle(p,time,leg,s,left,s.FootLengthHeightFraction*body.Height);
                float3 socket=math.rotate(math.mul(p.Rotation,PelvisRotation(p,time)),leg.UpperReference-body.HipsReference);
                float3 delta=ankle-hips-socket;
                float horizontalSquared=math.lengthsq(delta.xz),a=leg.UpperLength,b=leg.LowerLength;
                float innerSquared=math.max(0f,a*a+b*b+2f*a*b*math.cos(leg.FlexionLimitsRadians.y));
                float near=math.sqrt(innerSquared)+ContactMargin*p.ReferenceLegLength;
                float far=math.sqrt(math.max(0f,a*a+b*b+2f*a*b*math.cos(leg.FlexionLimitsRadians.x)))
                    -ContactMargin*p.ReferenceLegLength;
                if(near>far||horizontalSquared>far*far) return false;
                float centre=ankle.y-socket.y,vertical=math.sqrt(math.max(0f,far*far-horizontalSquared));
                lower=math.max(lower,centre-vertical);upper=math.min(upper,centre+vertical);
                if(horizontalSquared<near*near)
                {
                    float gap=math.sqrt(near*near-horizontalSquared);
                    if(AnnulusGoalAboveJoint(delta,innerSquared,ReferenceLegReach(p,time,leg,left).y))
                        upper=math.min(upper,centre-gap);
                    else lower=math.max(lower,centre+gap);
                }
            }
            if(!supported||lower>upper) return false;
            height=math.clamp(hips.y,lower,upper);
            return true;
        }

        private static void BakeFloorDeparture(ref UHPAMantleReferencePoses poses,in UHPAMantlePlan p,
            in UHPABodyData body,in UHPAGaitSettings s)
        {
            float departure=math.max(p.Times.LeadOff,p.Times.TrailOff);
            float recovery=p.Times.LeadOn>departure?p.Times.LeadOn:p.Times.TrailOn;
            var corrections=new FixedList512Bytes<float>();
            int last=-1;
            for(int i=0;i<poses.Length;i++)
            {
                var pose=poses[i];float correction=0f;
                if(pose.Time>=p.Times.HandPlant&&pose.Time<=departure
                    &&TryFloorSupportHeight(p,pose.Time,body,s,pose.Hips,out float y))
                {correction=y-pose.Hips.y;pose.Hips.y=y;poses[i]=pose;}
                corrections.Add(correction);
                if(pose.Time==departure) last=i;
            }
            if(last<0||recovery<=departure) return;
            float offset=corrections[last];
            int previous=math.max(0,last-1),before=math.max(0,previous-1);
            float velocity=previous==last?0f:IncomingTangent(poses[before].Time,corrections[before],
                poses[previous].Time,corrections[previous],departure,offset);
            // Retarget hypothesis anchored by measured events: preserve the final floor solution and
            // its one-sided correction rate, then recover the unmodified body at the next measured top
            // support (RIGHT for I7/I15, LEFT when the I1 floor push continues past right touchdown). No floor constraint is evaluated after departure; all intervening keys carry
            // the same Hermite correction, so recovery cannot snap at an incidental source knot.
            for(int i=last+1;i<poses.Length&&poses[i].Time<recovery;i++)
            {
                var pose=poses[i];
                float correction=Hermite(offset,0f,velocity,0f,(pose.Time-departure)/(recovery-departure),recovery-departure);
                pose.Hips.y+=correction;poses[i]=pose;corrections[i]=correction;
            }
            for(int i=0;i<poses.Length;i++)
            {
                if(corrections[i]==0f) continue;
                var pose=poses[i];var source=Source(p,pose.Time);
                // Refit against the original guarded bone goals, not a projection made for the old hip.
                pose.RightSole=FootKey(p,body,s,source,pose.Time,false);
                pose.LeftSole=FootKey(p,body,s,source,pose.Time,true);
                RetargetHands(ref pose,p,body,s);
                RetargetFreeFoot(ref pose,p,body,s,false);RetargetFreeFoot(ref pose,p,body,s,true);
                poses[i]=pose;
            }
        }

        // Classify the branch using the ACTUAL joint annulus, not its extra contact margin. A solved
        // sphere boundary can round a float inside the padded radius while remaining physically valid.
        // Keep that BODY branch and still enforce the complete padded bound below. Only a goal inside
        // the actual hole (or an equidistant vertical tie) needs the captured FK branch as a fallback.
        private static bool AnnulusGoalAboveJoint(float3 goalMinusJoint, float jointInnerSquared, float referenceReachY)
            => math.lengthsq(goalMinusJoint) >= jointInnerSquared && goalMinusJoint.y != 0f
                ? goalMinusJoint.y > 0f : referenceReachY > 0f;

        // Torso hinging changes the arm's vertical branch relative to a locked wrist. Even inside
        // the hole, project to the closest BODY interval; the unhinged captured wrist Y can cross zero
        // independently and must not reflect the torso. Only the equidistant tie needs source guidance.
        private static bool ArmGoalAboveJoint(in UHPAMantlePlan p, float time, in UHPALimbData arm,
            bool left, float3 goalMinusJoint, float hinge)
        {
            if(goalMinusJoint.y!=0f) return goalMinusJoint.y>0f;
            float3 reference=ArmReferenceReach(p,time,arm,left);
            return math.rotate(quaternion.AxisAngle(p.Right,hinge),reference).y>0f;
        }

        /// <summary>Analytic contact-height interval for the interpolated reference pose. Measured limb
        /// lengths and flexion limits determine the interval; no pose/time scans or iterative search.</summary>
        public static float FitContactHeight(in UHPAMantlePlan p, float t, in UHPABodyData body,
            in UHPAGaitSettings s, float3 hips, quaternion pelvis, in UHPAFootGaitOutput leftFoot,
            in UHPAFootGaitOutput rightFoot)
        {
            float floor = float.MinValue, ceiling = float.MaxValue;
            float margin = ContactMargin * body.MinimumLegReach;
            quaternion worldPelvis = math.mul(p.Rotation, pelvis);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var foot = left ? leftFoot : rightFoot;
                if (foot.Planted == 0)
                {
                    float off = left ? p.Times.TrailOff : p.Times.LeadOff, on = left ? p.Times.TrailOn : p.Times.LeadOn;
                    // Once the reference arc crosses above the edge, keep that incoming target reachable
                    // too. Its height cannot be lowered through the solid top to satisfy a leg bound.
                    if (t <= off || t >= on || t < FreeFootCrossingTime(p, left)) continue;
                }
                var leg = left ? body.LeftLeg : body.RightLeg;
                float3 offset = math.rotate(worldPelvis, leg.UpperReference - body.HipsReference);
                float3 delta = foot.Position - hips - offset;
                float horizontal2 = math.lengthsq(delta.xz);
                float a = leg.UpperLength, b = leg.LowerLength;
                float jointInnerSquared = math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.y));
                float near = math.sqrt(jointInnerSquared) + margin;
                float far = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.x))) - margin;
                float centre = foot.Position.y - offset.y;
                float vertical = math.sqrt(math.max(0f, far*far - horizontal2));
                floor = math.max(floor, centre - vertical);
                ceiling = math.min(ceiling, centre + vertical);
                // Unequal target segments can put the ankle ABOVE the hip socket while preserving
                // the captured joint directions. Select the reference FK annulus branch, not +sqrt.
                if (horizontal2 < near*near)
                {
                    float gap=math.sqrt(near*near-horizontal2);
                    if(AnnulusGoalAboveJoint(delta,jointInnerSquared,ReferenceLegReach(p,t,leg,left).y))
                        ceiling=math.min(ceiling,centre-gap);
                    else floor=math.max(floor,centre+gap);
                }
            }
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                float armRelease = (left ? p.Times.LeftRelease : p.Times.RightRelease);
                if (t < p.Times.HandPlant || t > armRelease) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = (left ? p.LeftPalm : p.RightPalm) + p.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 shoulder = math.rotate(p.Rotation, ShoulderInRoot(p, t, body, arm, float3.zero));
                float3 armDelta = hips + shoulder - wrist;
                float horizontal2 = math.lengthsq(armDelta.xz);
                float reach = math.max(0f, CrawlBodySolver.MaximumArmDistance(arm) - margin);
                float jointInnerSquared = math.max(0f, arm.UpperLength * arm.UpperLength
                    + arm.LowerLength * arm.LowerLength + 2f * arm.UpperLength * arm.LowerLength
                    * math.cos(arm.FlexionLimitsRadians.y));
                float near = math.sqrt(jointInnerSquared) + margin;
                float vertical = math.sqrt(math.max(0f, reach*reach - horizontal2));
                floor = math.max(floor, wrist.y - shoulder.y - vertical);
                ceiling = math.min(ceiling, wrist.y - shoulder.y + vertical);
                if (horizontal2 < near * near)
                {
                    float gap=math.sqrt(near*near-horizontal2);
                    if(ArmGoalAboveJoint(p,t,arm,left,-armDelta,Sample(p,t).TorsoHinge))
                        ceiling=math.min(ceiling,wrist.y-shoulder.y-gap);
                    else floor=math.max(floor,wrist.y-shoulder.y+gap);
                }
            }
            return floor <= ceiling ? math.clamp(hips.y, floor, ceiling) : hips.y;
        }

        private struct HandCircle
        {
            public double Constant, Cosine, Sine, MinimumSquared, MaximumSquared;
            public byte Active;
        }

        private static void AddAngle(ref FixedList512Bytes<double> values, double angle)
        {
            int i = 0;
            while (i < values.Length && values[i] < angle) i++;
            if (i < values.Length && values[i] == angle) return;
            values.Add(angle);
            for (int j = values.Length - 1; j > i; j--) values[j] = values[j - 1];
            values[i] = angle;
        }

        private static void AddCircleRoots(ref FixedList512Bytes<double> angles, double cosine, double sine,
            double constant, double maximum)
        {
            double radius = math.sqrt(cosine * cosine + sine * sine);
            if (radius < 1e-12d || math.abs(constant) > radius) return;
            double phase = math.atan2(sine, cosine), span = math.acos(math.clamp(constant / radius, -1d, 1d));
            for (int sign = -1; sign <= 1; sign += 2)
                for (int turn = -1; turn <= 1; turn++)
                {
                    double angle = phase + sign * span + turn * (2d * System.Math.PI);
                    if (angle > 0d && angle < maximum) AddAngle(ref angles, angle);
                }
        }

        private static void CacheArmReference(ref UHPAMantlePlan p,in UHPABodyData body,in UHPAGaitSettings s,bool left)
        {
            var arm=left?body.LeftArm:body.RightArm;
            bool has=left?body.HasLeftClavicle:body.HasRightClavicle;
            float3 pivot=has?(left?body.LeftClavicleReference:body.RightClavicleReference):body.ChestReference;
            if(left)
            {
                p.ReferenceLeftArmPivot=pivot-body.ChestReference;
                p.ReferenceLeftArmSegment=arm.UpperReference-pivot;
                p.ReferenceLeftPalmDepth=CrawlContact.PalmDepth(arm,body,s);
            }
            else
            {
                p.ReferenceRightArmPivot=pivot-body.ChestReference;
                p.ReferenceRightArmSegment=arm.UpperReference-pivot;
                p.ReferenceRightPalmDepth=CrawlContact.PalmDepth(arm,body,s);
            }
            if(has) p.ReferenceArmClavicles|=(byte)(left?1:2);
            double margin=ContactMargin*p.ReferenceLegLength;
            double inner=math.sqrt(math.max(0d,(double)arm.UpperLength*arm.UpperLength
                +(double)arm.LowerLength*arm.LowerLength+2d*arm.UpperLength*arm.LowerLength
                *math.cos(arm.FlexionLimitsRadians.y)))+margin;
            double outer=math.max(0d,CrawlBodySolver.MaximumArmDistance(arm)-margin);
            if(left){p.ReferenceArmMinimumSquared.x=inner*inner;p.ReferenceArmMaximumSquared.x=outer*outer;}
            else{p.ReferenceArmMinimumSquared.y=inner*inner;p.ReferenceArmMaximumSquared.y=outer*outer;}
        }

        private static HandCircle CachedContactCircle(in UHPAMantlePlan p,float time,float3 hips,bool left)
        {
            if(time<p.Times.HandPlant || time>(left?p.Times.LeftRelease:p.Times.RightRelease)
                || (left?p.LeftPalmUsed:p.RightPalmUsed)==0) return default;
            int side=left?0:1;
            if(p.ReferenceArmMaximumSquared[side]<=0d) return default;
            var source=Source(p,time);
            float3 pivot=math.rotate(source.PelvisRotation,p.ReferenceHipToSpine);
            float3 armPivot=left?p.ReferenceLeftArmPivot:p.ReferenceRightArmPivot;
            float3 segment=left?p.ReferenceLeftArmSegment:p.ReferenceRightArmSegment;
            quaternion motion=(p.ReferenceArmClavicles&(left?1:2))!=0?ClavicleMotion(p,time,left):quaternion.identity;
            // Keep the same operation order as the virtual/native shoulder origin, including the
            // subtraction of the spine pivot used by the analytic circle construction.
            float3 shoulder=pivot+math.rotate(source.SpineRotation,p.ReferenceSpineToChest)
                +math.rotate(source.ChestRotation,armPivot)
                +math.rotate(math.mul(source.ChestRotation,motion),segment);
            float3 v=shoulder-pivot;
            float3 wrist=(left?p.LeftPalm:p.RightPalm)+p.TopNormal*(left?p.ReferenceLeftPalmDepth:p.ReferenceRightPalmDepth);
            float3 d=math.rotate(math.inverse(p.Rotation),wrist-hips)-pivot;
            double dx=(double)d.x-v.x;
            return new HandCircle
            {
                Active=1,Constant=dx*dx+(double)d.y*d.y+(double)d.z*d.z+(double)v.y*v.y+(double)v.z*v.z,
                Cosine=(double)d.y*v.y+(double)d.z*v.z,Sine=(double)d.z*v.y-(double)d.y*v.z,
                MinimumSquared=p.ReferenceArmMinimumSquared[side],MaximumSquared=p.ReferenceArmMaximumSquared[side]
            };
        }

        private static HandCircle MakeHandCircle(in UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s, bool left)
        {
            if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0
                || pose.Time > (left ? p.Times.LeftRelease : p.Times.RightRelease)) return default;
            var arm = left ? body.LeftArm : body.RightArm;
            float3 wrist = Palm(p, pose.Time, left) + p.TopNormal * CrawlContact.PalmDepth(arm, body, s);
            float3 pivot = math.rotate(PelvisRotation(p, pose.Time), body.SpineReference - body.HipsReference);
            float3 d = math.rotate(math.inverse(p.Rotation), wrist - pose.Hips) - pivot;
            float3 v = ShoulderInRoot(p, body, arm, float3.zero, pose.Time, 0f) - pivot;
            double margin = ContactMargin * p.ReferenceLegLength;
            double outer = math.max(0d, CrawlBodySolver.MaximumArmDistance(arm) - margin);
            double inner = math.sqrt(math.max(0d, (double)arm.UpperLength * arm.UpperLength
                + (double)arm.LowerLength * arm.LowerLength + 2d * arm.UpperLength * arm.LowerLength
                * math.cos(arm.FlexionLimitsRadians.y))) + margin;
            double dx = (double)d.x - v.x;
            return new HandCircle
            {
                Active = 1,
                Constant = dx*dx + (double)d.y*d.y + (double)d.z*d.z + (double)v.y*v.y + (double)v.z*v.z,
                Cosine = (double)d.y*v.y + (double)d.z*v.z,
                Sine = (double)d.z*v.y - (double)d.y*v.z,
                MinimumSquared = inner * inner, MaximumSquared = outer * outer
            };
        }

        private static void AddHandCircleRoots(ref FixedList512Bytes<double> angles, in HandCircle circle, double maximum)
        {
            if (circle.Active == 0) return;
            AddCircleRoots(ref angles, circle.Cosine, circle.Sine, .5d * (circle.Constant - circle.MinimumSquared), maximum);
            AddCircleRoots(ref angles, circle.Cosine, circle.Sine, .5d * (circle.Constant - circle.MaximumSquared), maximum);
        }
        private static bool HandCircleFits(in HandCircle circle, double angle)
        {
            if (circle.Active == 0) return true;
            double squared = circle.Constant - 2d * (circle.Cosine * math.cos(angle) + circle.Sine * math.sin(angle));
            return squared >= circle.MinimumSquared && squared <= circle.MaximumSquared;
        }
        private static bool HandCirclesFit(in HandCircle left, in HandCircle right, double angle)
            => HandCircleFits(left, angle) && HandCircleFits(right, angle);

        private static void TrunkVectors(in UHPAMantlePlan p, float time, in UHPABodyData body, out float3 pivot, out float3 rotating)
        {
            GlobalTorso(p, time, 0f, out var pelvis, out var spine, out var chest);
            pivot = math.rotate(pelvis, body.SpineReference - body.HipsReference);
            rotating = math.rotate(spine, body.ChestReference - body.SpineReference)
                + math.rotate(chest, body.NeckReference - body.ChestReference);
        }
        public static float ActualTrunkPitch(in UHPAMantlePlan p, float time, in UHPABodyData body, float hinge)
        {
            TrunkVectors(p, time, body, out var pivot, out var rotating);
            float3 vector = pivot + math.rotate(quaternion.RotateX(hinge), rotating);
            return math.atan2(vector.z, vector.y);
        }
        private static void CachedTrunkVectors(in UHPAMantlePlan p, float time, out float3 pivot, out float3 rotating)
        {
            var source = Source(p,time);
            pivot = math.rotate(source.PelvisRotation,p.ReferenceHipToSpine);
            rotating = math.rotate(source.SpineRotation,p.ReferenceSpineToChest)
                + math.rotate(source.ChestRotation,p.ReferenceChestToNeck);
        }

        private static double TrunkPitch(float3 pivot, float3 rotating, double angle)
            => math.atan2(pivot.z + rotating.y*math.sin(angle) + rotating.z*math.cos(angle),
                pivot.y + rotating.y*math.cos(angle) - rotating.z*math.sin(angle));

        // Exact circle/ray intersection, including both ±cap boundaries. Target proportions can put
        // the unmodified source trunk slightly beyond the source's observable cap; a negative hinge
        // then corrects that discrepancy without changing the captured pelvis. Preserve valid hinges.
        private static float LimitTrunkHinge(in UHPAMantlePlan p, float time, float desired)
        {
            CachedTrunkVectors(p,time,out var u,out var v);
            if(math.abs(TrunkPitch(u,v,desired))<=p.PeakPitch) return desired;
            const double pi=System.Math.PI;
            var roots=new FixedList512Bytes<double>();
            AddAngle(ref roots,0d); AddAngle(ref roots,2d*pi);
            for(int side=-1;side<=1;side+=2)
            {
                double cap=side*p.PeakPitch, ny=-math.sin(cap), nz=math.cos(cap);
                // Shift θ by π so the existing root utility covers the full signed angle interval.
                AddCircleRoots(ref roots,-(ny*v.y+nz*v.z),-(-ny*v.z+nz*v.y),
                    -(ny*u.y+nz*u.z),2d*pi);
            }
            double chosen=desired, distance=double.MaxValue;
            for(int i=0;i<roots.Length-1;i++)
            {
                double lower=roots[i]-pi,upper=roots[i+1]-pi;
                if(math.abs(TrunkPitch(u,v,(lower+upper)*.5d))>p.PeakPitch) continue;
                double candidate=math.clamp((double)desired,lower,upper);
                double change=math.abs(candidate-desired);
                if(change<distance){chosen=candidate;distance=change;}
            }
            return (float)chosen;
        }

        private static void AddShiftedHandRoots(ref FixedList512Bytes<double> roots,in HandCircle circle)
        {
            if(circle.Active==0) return;
            // θ=φ−π: retain the complete signed hinge interval and classify the actual spherical bounds.
            AddCircleRoots(ref roots,-circle.Cosine,-circle.Sine,.5d*(circle.Constant-circle.MinimumSquared),2d*System.Math.PI);
            AddCircleRoots(ref roots,-circle.Cosine,-circle.Sine,.5d*(circle.Constant-circle.MaximumSquared),2d*System.Math.PI);
        }

        private static float LimitReferenceHinge(in UHPAMantlePlan p,float time,float3 hips,float desired)
        {
            // Only supporting palms have the same fixed world target as the native arm job. Captured
            // entry wrists follow another path, so this projection deliberately begins at HandPlant.
            var left=CachedContactCircle(p,time,hips,true);var right=CachedContactCircle(p,time,hips,false);
            if(left.Active==0&&right.Active==0) return LimitTrunkHinge(p,time,desired);
            CachedTrunkVectors(p,time,out var u,out var v);
            if(math.abs(TrunkPitch(u,v,desired))<=p.PeakPitch&&HandCirclesFit(left,right,desired)) return desired;
            const double pi=System.Math.PI;
            var roots=new FixedList512Bytes<double>();AddAngle(ref roots,0d);AddAngle(ref roots,2d*pi);
            for(int side=-1;side<=1;side+=2)
            {
                double cap=side*p.PeakPitch,ny=-math.sin(cap),nz=math.cos(cap);
                AddCircleRoots(ref roots,-(ny*v.y+nz*v.z),-(-ny*v.z+nz*v.y),-(ny*u.y+nz*u.z),2d*pi);
            }
            AddShiftedHandRoots(ref roots,left);AddShiftedHandRoots(ref roots,right);
            double chosen=desired,distance=double.MaxValue;
            for(int i=0;i<roots.Length-1;i++)
            {
                double lower=roots[i]-pi,upper=roots[i+1]-pi,middle=(lower+upper)*.5d;
                if(math.abs(TrunkPitch(u,v,middle))>p.PeakPitch||!HandCirclesFit(left,right,middle)) continue;
                double candidate=math.clamp((double)desired,lower,upper),change=math.abs(candidate-desired);
                if(change<distance){chosen=candidate;distance=change;}
            }
            // An empty joint intersection is not repaired by moving the reference hips/feet. Retain
            // the trunk-only result so an incompatible arm remains visible to the physical reach checks.
            return distance<double.MaxValue?(float)chosen:LimitTrunkHinge(p,time,desired);
        }

        private static HandCircle LiveHandCircle(in UHPAMantlePlan p,float3 pivot,float3 shoulder,
            float3 wrist,bool left,bool active)
        {
            if(!active) return default;
            float3 d=math.rotate(math.inverse(p.Rotation),wrist-pivot);
            float3 v=math.rotate(math.inverse(p.Rotation),shoulder-pivot);
            double dx=(double)d.x-v.x;
            return new HandCircle{Active=1,Constant=dx*dx+(double)d.y*d.y+(double)d.z*d.z+(double)v.y*v.y+(double)v.z*v.z,
                Cosine=(double)d.y*v.y+(double)d.z*v.z,Sine=(double)d.z*v.y-(double)d.y*v.z,
                MinimumSquared=p.ReferenceArmMinimumSquared[left?0:1],MaximumSquared=p.ReferenceArmMaximumSquared[left?0:1]};
        }
        /// <summary>One signed spine hinge on the actual base-blended chain at fixed hips and wrist goals.
        /// This intersects analytic circle intervals; no body or contact point is searched or moved.</summary>
        public static bool TryLiveTrunkHinge(in UHPAMantlePlan p,float3 hips,float3 spine,float3 neck,
            float3 leftShoulder,float3 rightShoulder,float3 leftWrist,float3 rightWrist,
            bool leftActive,bool rightActive,out float hinge)
        {
            hinge=0f;if(!leftActive&&!rightActive) return true;
            var left=LiveHandCircle(p,spine,leftShoulder,leftWrist,true,leftActive);
            var right=LiveHandCircle(p,spine,rightShoulder,rightWrist,false,rightActive);
            float3 u=math.rotate(math.inverse(p.Rotation),spine-hips),v=math.rotate(math.inverse(p.Rotation),neck-spine);
            if(math.abs(TrunkPitch(u,v,0d))<=p.PeakPitch&&HandCirclesFit(left,right,0d)) return true;
            const double pi=System.Math.PI;
            var roots=new FixedList512Bytes<double>();AddAngle(ref roots,0d);AddAngle(ref roots,2d*pi);
            for(int side=-1;side<=1;side+=2)
            {
                double cap=side*p.PeakPitch,ny=-math.sin(cap),nz=math.cos(cap);
                AddCircleRoots(ref roots,-(ny*v.y+nz*v.z),-(-ny*v.z+nz*v.y),-(ny*u.y+nz*u.z),2d*pi);
            }
            AddShiftedHandRoots(ref roots,left);AddShiftedHandRoots(ref roots,right);
            double chosen=0d,distance=double.MaxValue;
            for(int i=0;i<roots.Length-1;i++)
            {
                double lower=roots[i]-pi,upper=roots[i+1]-pi,middle=(lower+upper)*.5d;
                if(math.abs(TrunkPitch(u,v,middle))>p.PeakPitch||!HandCirclesFit(left,right,middle)) continue;
                double candidate=math.clamp(0d,lower,upper);
                if(math.abs(candidate)<distance){chosen=candidate;distance=math.abs(candidate);}
            }
            if(distance==double.MaxValue) return false;
            hinge=(float)chosen;return true;
        }

        private static float MaximumTrunkHinge(in UHPAMantlePlan p, float time, in UHPABodyData body)
        {
            TrunkVectors(p, time, body, out var u, out var v);
            var roots = new FixedList512Bytes<double>();
            AddAngle(ref roots, 0d); AddAngle(ref roots, math.PI);
            for (int side = -1; side <= 1; side += 2)
            {
                double cap = side * p.PeakPitch;
                double ny = -math.sin(cap), nz = math.cos(cap);
                AddCircleRoots(ref roots, ny*v.y+nz*v.z, -ny*v.z+nz*v.y, -(ny*u.y+nz*u.z), math.PI);
            }
            for (int i = 0; i < roots.Length - 1; i++)
            {
                double middle = (roots[i] + roots[i + 1]) * .5d;
                double y = u.y + v.y*math.cos(middle) - v.z*math.sin(middle);
                double z = u.z + v.y*math.sin(middle) + v.z*math.cos(middle);
                if (math.abs(math.atan2(z, y)) > p.PeakPitch) return (float)roots[i];
            }
            return math.PI;
        }

        private static void RetargetHands(ref UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s)
        {
            // A lower box needs a forward hinge, not a crouch that folds the hanging knee into its face.
            // A shoulder-reach hinge acts about the actual spine pivot. Preserve the measured pelvis
            // frame so adapting the shoulders does not add artificial hip flexion to world-space legs.
            float allowed = MaximumTrunkHinge(p, pose.Time, body);
            var leftCircle = MakeHandCircle(pose, p, body, s, true);
            var rightCircle = MakeHandCircle(pose, p, body, s, false);
            var angles = new FixedList512Bytes<double>();
            AddAngle(ref angles, 0d); AddAngle(ref angles, allowed);
            AddHandCircleRoots(ref angles, leftCircle, allowed);
            AddHandCircleRoots(ref angles, rightCircle, allowed);
            double chosen = allowed;
            if (HandCirclesFit(leftCircle, rightCircle, 0d)) chosen = 0d;
            else for (int i = 0; i < angles.Length - 1; i++)
            {
                double middle = (angles[i] + angles[i + 1]) * .5d;
                if (!HandCirclesFit(leftCircle, rightCircle, middle)) continue;
                chosen = angles[i];
                break;
            }
            float extra = (float)chosen * EntryBlend(p,pose.Time);
            pose.TorsoHinge = extra;
            pose.Pitch = ActualTrunkPitch(p, pose.Time, body, extra);
            float low = float.MinValue, high = float.MaxValue, strength = 0f;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
                // Released hands follow their recorded path; they cannot keep pulling the pelvis onto
                // the planted ankle merely because a pose/animation blend still has nonzero weight.
                if (pose.Time > release) continue;
                float weight = EntryBlend(p,pose.Time);
                if (weight <= 0f) continue;
                strength = math.max(strength, weight);
                var arm = left ? body.LeftArm : body.RightArm;
                float3 palm = Palm(p, pose.Time, left);
                float3 wrist = palm + p.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 shoulder = math.rotate(p.Rotation,
                    ShoulderInRoot(p, body, arm, float3.zero, pose.Time, pose.TorsoHinge));
                float3 delta = pose.Hips + shoulder - wrist;
                float horizontal = math.length(delta.xz);
                float reach = math.max(0f, CrawlBodySolver.MaximumArmDistance(arm) - ContactMargin * p.ReferenceLegLength);
                float jointInnerSquared = math.max(0f, arm.UpperLength * arm.UpperLength
                    + arm.LowerLength * arm.LowerLength + 2f * arm.UpperLength * arm.LowerLength
                    * math.cos(arm.FlexionLimitsRadians.y));
                float near = math.sqrt(jointInnerSquared) + ContactMargin * p.ReferenceLegLength;
                float vertical = math.sqrt(math.max(0f, reach * reach - horizontal * horizontal));
                low = math.max(low, wrist.y - shoulder.y - vertical);
                high = math.min(high, wrist.y - shoulder.y + vertical);
                if (horizontal * horizontal < near * near)
                {
                    float gap=math.sqrt(near*near-horizontal*horizontal);
                    if(ArmGoalAboveJoint(p,pose.Time,arm,left,-delta,pose.TorsoHinge))
                        high=math.min(high,wrist.y-shoulder.y-gap);
                    else low=math.max(low,wrist.y-shoulder.y+gap);
                }
            }
            if (low <= high && high < float.MaxValue)
                pose.Hips.y = math.lerp(pose.Hips.y, math.clamp(pose.Hips.y, low, high), strength);
        }

        private static void RetargetFreeFoot(ref UHPAMantleReferencePose pose,in UHPAMantlePlan p,
            in UHPABodyData body,in UHPAGaitSettings s,bool left)
        {
            float off=left?p.Times.TrailOff:p.Times.LeadOff;
            // Keep the departure-anchored goal through the whole free swing. Edge crossing does
            // not disable the anatomical annulus; its calibrated half-plane becomes the real top.
            if(pose.Time<=off||pose.Time>=(left?p.Times.TrailOn:p.Times.LeadOn)) return;
            var leg=left?body.LeftLeg:body.RightLeg;
            quaternion rotation=ReferenceFootRotation(p,pose.Time,leg,s,left,s.FootLengthHeightFraction*body.Height);
            float3 joint=pose.Hips+math.rotate(math.mul(p.Rotation,PelvisRotation(p,pose.Time)),
                leg.UpperReference-body.HipsReference);
            float3 offset=SoleOffset(leg,rotation);
            float3 ankle=(left?pose.LeftSole:pose.RightSole)+offset;
            float3 target=ReferenceFreeAnkle(p,pose.Time,leg,left,joint,ankle,rotation,s.FootLengthHeightFraction*body.Height)-offset;
            if(left) pose.LeftSole=target;else pose.RightSole=target;
        }

        /// <summary>Transport the measured knee pole from recorded reach to retargeted reach. A thigh
        /// vector used directly as an IK hint can become parallel to the new reach and flip at that crossing.</summary>
        private static void CachePoleAnticipation(ref UHPAMantlePlan p,in UHPABodyData body,in UHPAGaitSettings settings)
        {
            float blend=Blend(p);
            p.PoleAnticipationStartTime=math.lerp(PlanTime(p,Key(2).T,false),PlanTime(p,HighKey(2).T,true),blend);
            p.PoleAnticipationPeakTime=math.lerp(PlanTime(p,Key(3).T,false),PlanTime(p,HighKey(3).T,true),blend);
            p.PoleAnticipationEndTime=math.lerp(PlanTime(p,Key(4).T,false),PlanTime(p,HighKey(4).T,true),blend);
            p.RightPoleAnticipation=0f;
            float time=p.PoleAnticipationPeakTime;
            GaitCycle.ReferenceLegGoalForPlan(p,body,settings,time,false,out var hips,out var pelvis,out var ankle);
            var leg=body.RightLeg;
            float3 joint=hips+math.rotate(pelvis,leg.UpperReference-body.HipsReference);
            float3 reach=ankle-joint,raw=KneeBend(p,time,leg,false,reach);
            quaternion inverse=math.inverse(p.Rotation);
            float3 localReach=math.rotate(inverse,reach),localRaw=math.rotate(inverse,raw);
            float3 limited=MantleCycle.LimitHipPole(leg,localReach,localRaw,math.mul(inverse,pelvis),settings.MantleHipFlexionDegrees);
            float3 axis=math.normalizesafe(localReach);
            p.RightPoleAnticipation=math.atan2(math.dot(axis,math.cross(localRaw,limited)),math.dot(localRaw,limited));
        }
        private static float Quintic(float u)
        {
            u=math.saturate(u);
            return u*u*u*(10f+u*(-15f+6f*u));
        }
        /// <summary>Retarget hypothesis: anticipate the derived middle-key hip-limit adaptation
        /// through captured I7f615/645/705 or I15f825/855/885. Boundary-only samples follow this
        /// same C2 field; they do not reset it and create a last-frame knee correction.</summary>
        public static float KneePoleAnticipation(in UHPAMantlePlan p,float time)
        {
            if(p.RightPoleAnticipation==0f||time<=p.PoleAnticipationStartTime||time>=p.PoleAnticipationEndTime) return 0f;
            if(time==p.PoleAnticipationPeakTime) return p.RightPoleAnticipation;
            float phase=SourceProgress(p,time),peak=SourceProgress(p,p.PoleAnticipationPeakTime);
            float weight=time<p.PoleAnticipationPeakTime
                ?Quintic((phase-SourceProgress(p,p.PoleAnticipationStartTime))/(peak-SourceProgress(p,p.PoleAnticipationStartTime)))
                :1f-Quintic((phase-peak)/(SourceProgress(p,p.PoleAnticipationEndTime)-peak));
            return p.RightPoleAnticipation*weight;
        }

        private static SourceKey KneeSample(in UHPAMantlePlan p, float t, bool left)
            => LimbSource(p, t, left);

        public static float3 KneeBend(in UHPAMantlePlan p, float t, bool left, float3 reach)
        {
            var key = KneeSample(p, t, left);
            float3 original = Vector(p, left ? key.LeftReach : key.RightReach);
            float3 thigh = Vector(p, left ? key.LeftKnee : key.RightKnee);
            return TransportPole(p, original, thigh, reach);
        }

        /// <summary>First construct the reference with this body's actual segment proportions, then
        /// transport its pole to the surface-warped ankle goal. Exact FK is unchanged; off-plane warps
        /// preserve the target body's reference plane rather than the performer's segment-ratio frame.</summary>
        public static float3 KneeBend(in UHPAMantlePlan p, float t, in UHPALimbData leg, bool left, float3 reach)
        {
            var key = KneeSample(p, t, left);
            float3 pole=ProportionedPole(p, leg, Vector(p, left ? key.LeftReach : key.RightReach),
                Vector(p, left ? key.LeftKnee : key.RightKnee), reach);
            float angle=left?0f:KneePoleAnticipation(p,t);
            if(angle==0f) return pole;
            float3 cross=math.normalizesafe(math.cross(math.normalizesafe(reach),pole));
            return pole*math.cos(angle)+cross*math.sin(angle);
        }

        private static SourceKey ArmSource(in UHPAMantlePlan p, float t)
            => Interpolate(LowSource(SourceTime(p, t, false)), HighArmSource(SourceTime(p, t, true)), Blend(p), t);
        /// <summary>Measured arm directions with destination segment lengths, in the world ledge frame.</summary>
        public static float3 ArmReferenceReach(in UHPAMantlePlan p, float t, in UHPALimbData arm, bool left)
        {
            var key = ArmSource(p, t);
            float3 upper = Vector(p, left ? key.LeftElbow : key.RightElbow);
            float3 reach = Vector(p, left ? key.LeftArmReach : key.RightArmReach);
            return math.normalizesafe(upper) * arm.UpperLength + math.normalizesafe(reach - upper) * arm.LowerLength;
        }

        /// <summary>The recorded elbow plane, retargeted to the actual shoulder-wrist reach.</summary>
        public static float3 ArmBend(in UHPAMantlePlan p, float t, bool left, float3 reach)
        {
            var key = ArmSource(p, t);
            return TransportPole(p, Vector(p, left ? key.LeftArmReach : key.RightArmReach),
                Vector(p, left ? key.LeftElbow : key.RightElbow), reach);
        }

        public static float3 ArmBend(in UHPAMantlePlan p, float t, in UHPALimbData arm, bool left, float3 reach)
        {
            var key = ArmSource(p, t);
            return ProportionedPole(p, arm, Vector(p, left ? key.LeftArmReach : key.RightArmReach),
                Vector(p, left ? key.LeftElbow : key.RightElbow), reach);
        }

        private static float3 ProportionedPole(in UHPAMantlePlan p, in UHPALimbData limb,
            float3 originalReach, float3 originalUpper, float3 reach)
        {
            float3 upper = math.normalizesafe(originalUpper) * limb.UpperLength;
            float3 lower = math.normalizesafe(originalReach - originalUpper) * limb.LowerLength;
            return TransportPole(p, upper + lower, upper, reach);
        }

        private static float3 TransportPole(in UHPAMantlePlan p, float3 original, float3 thigh, float3 reach)
        {
            float3 a = math.normalizesafe(original, new float3(0, -1, 0));
            float3 b = math.normalizesafe(reach, a);
            float3 pole = math.normalizesafe(thigh - a * math.dot(thigh, a), p.Into);
            float cosine = math.dot(a, b);
            quaternion transport = cosine < -.99999f
                ? quaternion.AxisAngle(math.normalizesafe(math.cross(a, pole), p.Right), math.PI)
                : new quaternion(math.normalizesafe(new float4(math.cross(a, b), 1f + cosine), new float4(0,0,0,1)));
            return math.normalizesafe(math.rotate(transport, pole), p.Into);
        }

        private static float3 LowPalm(float t, bool left)
        {
            if(t<0f) { var key=LowSource(t); return left?key.LeftPalm:key.RightPalm; }
            if (t < HandPlant)
            {
                const float boundary = 30f / 420f;
                float3 start = left ? Key(0).LeftPalm : Key(0).RightPalm;
                float3 apex = left ? Departure.LeftPalm : Departure.RightPalm;
                float3 end = left ? Key(1).LeftPalm : Key(1).RightPalm;
                float3 rate = Tangent(0f, start, boundary, apex, HandPlant, end);
                return t < boundary
                    ? Hermite(start, apex, float3.zero, rate, math.saturate(t / boundary), boundary)
                    : Hermite(apex, end, rate, float3.zero, math.saturate((t - boundary) / (HandPlant - boundary)), HandPlant - boundary);
            }
            int i = 0;
            for (; i < KeyCount - 2 && t > Key(i + 1).T; i++) { }
            var a = Key(i); var b = Key(i + 1);
            var before = Key(math.max(0, i - 1)); var after = Key(math.min(KeyCount - 1, i + 2));
            float3 pa = left ? a.LeftPalm : a.RightPalm, pb = left ? b.LeftPalm : b.RightPalm;
            float3 prev = left ? before.LeftPalm : before.RightPalm, next = left ? after.LeftPalm : after.RightPalm;
            float3 va = i == 0 ? float3.zero : Tangent(before.T, prev, a.T, pa, b.T, pb);
            float3 vb = i + 1 == KeyCount - 1 ? float3.zero : Tangent(a.T, pa, b.T, pb, after.T, next);
            float span = b.T - a.T;
            return Hermite(pa, pb, va, vb, math.saturate((t - a.T) / span), span);
        }

        private static float3 SourcePalm(in UHPAMantlePlan p, float t, bool left)
        {
            float3 low = LowPalm(SourceTime(p, t, false), left);
            var high = HighArmSource(SourceTime(p, t, true));
            return math.lerp(low, left ? high.LeftPalm : high.RightPalm, Blend(p));
        }

        /// <summary>Unsmooth captured source progress to its measured reach apex, independent of profile seconds.</summary>
        public static float EntryPhase(in UHPAMantlePlan p,float time)
        {
            if(time<=0f) return 0f;if(time>=p.HandApexTime) return 1f;
            float start=SourceProgress(p,0f),end=SourceProgress(p,p.HandApexTime);
            return math.saturate((SourceProgress(p,time)-start)/(end-start));
        }
        private static float PhaseDerivative(in UHPAMantlePlan p,float time,bool high)
        {
            float t=CanonicalClock(p,time);
            if(t<=ClockKnot(p,1)) return ClockSlope(p,1,high);
            int i=0;for(;i<7&&t>ClockKnot(p,i+1);i++) { }
            float begin=ClockKnot(p,i),span=ClockKnot(p,i+1)-begin,u=math.saturate((t-begin)/span);
            return ((6f*u*u-6f*u)*SourceKnot(i,high)+(3f*u*u-4f*u+1f)*span*ClockSlope(p,i,high)
                +(-6f*u*u+6f*u)*SourceKnot(i+1,high)+(3f*u*u-2f*u)*span*ClockSlope(p,i+1,high))/span;
        }
        public static float EntryPhaseRateAtStart(in UHPAMantlePlan p)
        {
            float range=SourceProgress(p,p.HandApexTime)-SourceProgress(p,0f);
            float rate=math.lerp(PhaseDerivative(p,0f,false),PhaseDerivative(p,0f,true),Blend(p));
            return rate/(range*(p.SourceClockDuration>0f?p.SourceClockDuration:p.Duration));
        }
        private static float3 HermiteRate(float3 a,float3 b,float3 va,float3 vb,float u,float span)
            => ((6f*u*u-6f*u)*a+(3f*u*u-4f*u+1f)*span*va
                +(-6f*u*u+6f*u)*b+(3f*u*u-2f*u)*span*vb)/span;
        private static float3 LowPalmRate(float t,bool left,bool outgoing)
        {
            if(t<0f||(t==0f&&!outgoing))
            {
                int i=0;for(;i<7&&(outgoing?t>=LowPrelude(i+1).T:t>LowPrelude(i+1).T);i++) { }
                var a=LowPrelude(i);var b=LowPrelude(i+1);
                return ((left?b.LeftPalm:b.RightPalm)-(left?a.LeftPalm:a.RightPalm))/(b.T-a.T);
            }
            const float apex=30f/420f;
            float3 start=left?Key(0).LeftPalm:Key(0).RightPalm,peak=left?Departure.LeftPalm:Departure.RightPalm;
            float3 end=left?Key(1).LeftPalm:Key(1).RightPalm;
            float3 rate=Tangent(0f,start,apex,peak,HandPlant,end);
            return t<apex?HermiteRate(start,peak,float3.zero,rate,math.saturate(t/apex),apex)
                :HermiteRate(peak,end,rate,float3.zero,math.saturate((t-apex)/(HandPlant-apex)),HandPlant-apex);
        }
        private static float3 HighPalmRate(float t,bool left,bool outgoing)
        {
            int i=0;for(;i<HighArmPreludeCount-2&&(outgoing?t>=HighArmPrelude(i+1).T:t>HighArmPrelude(i+1).T);i++) { }
            var a=HighArmPrelude(i);var b=HighArmPrelude(i+1);
            return ((left?b.LeftPalm:b.RightPalm)-(left?a.LeftPalm:a.RightPalm))/(b.T-a.T);
        }
        /// <summary>Exact one-sided recorded wrist derivative per unit EntryPhase, in world metres.</summary>
        /// <summary>End of the eased approach reach: the plant for low/mid boxes (their arms otherwise
        /// stretch out 0.2 s early), the recorded reach apex for the high box, where it nearly coincides.</summary>
        private static float ApproachEaseEnd(in UHPAMantlePlan p)
            => math.lerp(p.Times.HandPlant, p.HandApexTime, Blend(p));

        public static float3 EntryPalmTangent(in UHPAMantlePlan p,float time,bool left,bool outgoing)
        {
            float blend=Blend(p),rate=math.lerp(PhaseDerivative(p,time,false),PhaseDerivative(p,time,true),blend);
            if(rate==0f) return float3.zero;
            // Palm() samples the recorded hand path at the eased time tau = plant*u^2 before the plant.
            float tau=time,chain=1f;
            float easeEnd=ApproachEaseEnd(p);
            if((time<easeEnd||(time==easeEnd&&!outgoing))&&easeEnd>0f)
            {
                float u=math.saturate(time/easeEnd);
                tau=easeEnd*u*u;chain=2f*u;
            }
            float low=PhaseDerivative(p,tau,false)*chain,high=PhaseDerivative(p,tau,true)*chain;
            float3 derivative=math.lerp(LowPalmRate(SourceTime(p,tau,false),left,outgoing)*low,
                HighPalmRate(SourceTime(p,tau,true),left,outgoing)*high,blend);
            float range=SourceProgress(p,p.HandApexTime)-SourceProgress(p,0f);
            return Vector(p,derivative*(range*p.ReferenceLegLength/rate));
        }

        // Source-proportion contact adaptation: retain captured arm directions on measured target
        // anatomy at stable support. The recorded grip centre and all contact heights/depths stay fixed.
        private static void CacheSourceGripWidth(ref UHPAMantlePlan p, in UHPABodyData body, in UHPAGaitSettings s)
        {
            float time=p.Times.HandPlant;
            float3 left=math.rotate(p.Rotation,ShoulderInRoot(p,body,body.LeftArm,float3.zero,time,0f))
                +ArmReferenceReach(p,time,body.LeftArm,true);
            float3 right=math.rotate(p.Rotation,ShoulderInRoot(p,body,body.RightArm,float3.zero,time,0f))
                +ArmReferenceReach(p,time,body.RightArm,false);
            float wristSpan=math.dot(right-left,p.Right);
            float offset=math.dot(p.TopNormal,p.Right)*(CrawlContact.PalmDepth(body.RightArm,body,s)
                -CrawlContact.PalmDepth(body.LeftArm,body,s));
            float oldSpan=math.dot(p.RightPalm-p.LeftPalm,p.Right);
            float halfDelta=(wristSpan-offset-oldSpan)*.5f;
            p.ReferenceGripWidthDelta=new float2(-halfDelta,halfDelta);
            p.LeftPalm-=p.Right*halfDelta;p.RightPalm+=p.Right*halfDelta;
        }
        // The target-width correction unloads over measured release/recovery source landmarks;
        // source phase makes this retarget envelope independent of the configured playback duration.
        private static float GripWidthRecovery(in UHPAMantlePlan p,float time,bool left)
        {
            float release=left?p.Times.LeftRelease:p.Times.RightRelease;
            if(time<=release)return 1f;
            float end=math.lerp(left?240f/420f:165f/420f,left?299f/464f:209f/464f,Blend(p));
            float start=SourceProgress(p,release);
            return 1f-Smooth((SourceProgress(p,time)-start)/math.max(end-start,1e-6f));
        }
        /// <summary>Recorded wrist displacement anchored to the real palm surface, with source contacts locked.</summary>
        public static float3 Palm(in UHPAMantlePlan p, float t, bool left)
        {
            float3 plant = left ? p.LeftPalm : p.RightPalm;
            plant+=p.Right*(left?p.ReferenceGripWidthDelta.x:p.ReferenceGripWidthDelta.y)*(GripWidthRecovery(p,t,left)-1f);
            float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
            if (t >= p.Times.HandPlant && t <= release) return plant;
            float anchor = t < p.Times.HandPlant ? p.Times.HandPlant : release;
            // Approach arms: the recorded reach starts while the feet are still walking, which reads as a
            // stiff zombie reach. Traverse the same recorded hand path later (quadratic ease-in on plan time up to the
            // plant) so the arms stay in their walking swing until just before the edge.
            float sample = t;
            float easeEnd = ApproachEaseEnd(p);
            if (t < easeEnd && easeEnd > 0f)
            {
                float u = math.saturate(t / easeEnd);
                sample = easeEnd * u * u;
            }
            return plant + Vector(p, (SourcePalm(p, sample, left) - SourcePalm(p, anchor, left)) * p.ReferenceLegLength);
        }

        /// <summary>Captured bone ankle with metric height and calibrated departure/contact endpoint
        /// warps. It deliberately excludes collision clearance so a free-foot guard is not a body target.</summary>
        private static float3 RawSwingAnkle(in UHPAMantlePlan p,in UHPABodyData body,in UHPAGaitSettings s,float t,bool left)
        {
            var leg=left?body.LeftLeg:body.RightLeg;
            float l=p.ReferenceLegLength,length=s.FootLengthHeightFraction*body.Height;
            float off=left?p.Times.TrailOff:p.Times.LeadOff,on=left?p.Times.TrailOn:p.Times.LeadOn;
            var source=Source(p,t);var departure=Source(p,off);var contact=Source(p,on);
            float3 local=(left?source.LeftAnkle:source.RightAnkle)*l;
            float3 from=(left?departure.LeftAnkle:departure.RightAnkle)*l;
            float3 to=(left?contact.LeftAnkle:contact.RightAnkle)*l;
            float heightScale=p.Height/(MeasuredHeight(p)*l);
            local.y*=heightScale;from.y*=heightScale;to.y*=heightScale;
            float3 ankle=World(p,local);
            float3 launch=FloorReferenceAnkle(p,off,leg,s,left,length)-World(p,from);
            quaternion onRotation=ReferenceFootRotation(p,on,leg,s,left,length);
            float3 destination=(left?p.TrailLanding:p.ReferenceLeadPlant)+SoleOffset(leg,onRotation);
            float progress=SourceSwingProgress(p,t,left);
            ankle+=launch*(1f-Smooth(progress))+(destination-World(p,to))*Smooth(progress);
            return ankle;
        }


        private static float3 FootKey(in UHPAMantlePlan p, in UHPABodyData body, in UHPAGaitSettings s, in SourceKey source, float t, bool left)
        {
            var leg = left ? body.LeftLeg : body.RightLeg;
            float l=p.ReferenceLegLength, length=s.FootLengthHeightFraction*body.Height;
            float off=left?p.Times.TrailOff:p.Times.LeadOff, on=left?p.Times.TrailOn:p.Times.LeadOn;
            quaternion rotation=ReferenceFootRotation(p,t,leg,s,left,length);
            if(t<=off) return FloorReferenceAnkle(p,t,leg,s,left,length)-SoleOffset(leg,rotation);
            if(left&&t>=on) return p.TrailLanding;
            if(!left&&t>=p.Times.LeadOn&&t<=RecenterOff(p)) return p.ReferenceLeadPlant;
            if(!left&&t>=RecenterOn(p)) return p.LeadLanding;
            if(!left&&t>RecenterOff(p))
            {
                float u=math.saturate((t-RecenterOff(p))/(RecenterOn(p)-RecenterOff(p)));
                return math.lerp(p.ReferenceLeadPlant,p.LeadLanding,Smooth(u))
                    +p.TopNormal*(FlatSoleClearance*l*math.sin(math.PI*u));
            }
            float progress=SourceSwingProgress(p,t,left);
            float3 local=(left?source.LeftAnkle:source.RightAnkle)*l;
            local.y*=p.Height/(MeasuredHeight(p)*l);
            float3 ankle=World(p,local);
            var departure=Source(p,off);var contact=Source(p,on);
            float3 from=(left?departure.LeftAnkle:departure.RightAnkle)*l;
            float3 to=(left?contact.LeftAnkle:contact.RightAnkle)*l;
            from.y*=p.Height/(MeasuredHeight(p)*l);to.y*=p.Height/(MeasuredHeight(p)*l);
            float3 launch=FloorReferenceAnkle(p,off,leg,s,left,length)-World(p,from);
            quaternion onRotation=ReferenceFootRotation(p,on,leg,s,left,length);
            float3 destination=(left?p.TrailLanding:p.ReferenceLeadPlant)+SoleOffset(leg,onRotation);
            ankle+=launch*(1f-Smooth(progress))+(destination-World(p,to))*Smooth(progress);
            float3 point=ankle-SoleOffset(leg,rotation);
            float crossingTime=FreeFootCrossingTime(p,left);
            float crossing=SourceSwingProgress(p,crossingTime,left);
            float extent=FootForwardExtent(p,leg,rotation,length,0f);
            // The exact crossing is a baked key: it must already satisfy the top-side clearance,
            // otherwise interpolation to touchdown carries a below-top key through the solid ledge.
            if(t<crossingTime)
            {
                float depth=math.dot(point-p.EdgePoint,p.Into);
                float maximum=-extent-ContactMargin*l;
                if(depth>maximum) point-=p.Into*(depth-maximum);
            }
            else
            {
                // The captured crossing is retargeted to a full calibrated shoe before descent.
                float3 crossLocal=(left?Source(p,crossingTime).LeftAnkle:Source(p,crossingTime).RightAnkle)*l;
                crossLocal.y*=p.Height/(MeasuredHeight(p)*l);
                float3 crossAnkle=World(p,crossLocal)+launch*(1f-Smooth(crossing))
                    +(destination-World(p,to))*Smooth(crossing);
                quaternion crossRotation=ReferenceFootRotation(p,crossingTime,leg,s,left,length);
                float crossDepth=math.dot(crossAnkle-SoleOffset(leg,crossRotation)-p.EdgePoint,p.Into);
                crossDepth=math.min(crossDepth,-FootForwardExtent(p,leg,crossRotation,length,0f)-ContactMargin*l);
                float finish=Smooth((progress-crossing)/math.max(1f-crossing,1e-6f));
                float targetDepth=math.dot((left?p.TrailLanding:p.ReferenceLeadPlant)-p.EdgePoint,p.Into);
                point+=p.Into*(math.lerp(crossDepth,targetDepth,finish)-math.dot(point-p.EdgePoint,p.Into));
                float minimum=FlatSoleClearance*l*(1f-finish);
                float height=math.dot(point-p.EdgePoint,p.TopNormal);
                if(height<minimum) point+=p.TopNormal*(minimum-height);
            }
            quaternion sole=math.mul(rotation,math.inverse(leg.EndRotationInRoot));
            float bottom=float.MaxValue;
            for(int i=0;i<4;i++) bottom=math.min(bottom,math.rotate(sole,FootClearance.SoleOffset(leg,length,i)).y);
            float ankleHeight=point.y+SoleOffset(leg,rotation).y;
            point.y+=math.max(0f,p.EdgePoint.y-p.Height-bottom-ankleHeight);
            return point;
        }

        private static float Tangent(float ta, float a, float tb, float b, float tc, float c)
        {
            float va = (b - a) / math.max(tb - ta, 1e-6f), vb = (c - b) / math.max(tc - tb, 1e-6f);
            if (va * vb <= 0f) return 0f;
            return math.sign(va) * math.min(math.abs((va + vb) * .5f), 3f * math.min(math.abs(va), math.abs(vb)));
        }
        private static float3 Tangent(float ta, float3 a, float tb, float3 b, float tc, float3 c)
            => new float3(Tangent(ta, a.x, tb, b.x, tc, c.x), Tangent(ta, a.y, tb, b.y, tc, c.y), Tangent(ta, a.z, tb, b.z, tc, c.z));
        // One-sided quadratic endpoint derivative from measured incoming knots. Its monotone Hermite
        // limiter uses the mathematical 3×secant bound; no post-contact timing or cached plan pose enters.
        private static float IncomingTangent(float ta, float a, float tb, float b, float tc, float c)
        {
            float previous = math.max(tb - ta, 1e-6f), last = math.max(tc - tb, 1e-6f);
            float before = (b - a) / previous, current = (c - b) / last;
            float derivative = ((2f * last + previous) * current - last * before) / (last + previous);
            if (derivative * current <= 0f) return 0f;
            return math.sign(current) * math.min(math.abs(derivative), 3f * math.abs(current));
        }
        private static float3 IncomingTangent(float ta, float3 a, float tb, float3 b, float tc, float3 c)
            => new float3(IncomingTangent(ta,a.x,tb,b.x,tc,c.x),IncomingTangent(ta,a.y,tb,b.y,tc,c.y),IncomingTangent(ta,a.z,tb,b.z,tc,c.z));

        private static float Hermite(float a, float b, float va, float vb, float u, float span)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * a + (u3 - 2f * u2 + u) * span * va
                + (-2f * u3 + 3f * u2) * b + (u3 - u2) * span * vb;
        }
        private static float3 Hermite(float3 a, float3 b, float3 va, float3 vb, float u, float span)
            => new float3(Hermite(a.x,b.x,va.x,vb.x,u,span), Hermite(a.y,b.y,va.y,vb.y,u,span), Hermite(a.z,b.z,va.z,vb.z,u,span));

        /// <summary>Continuous cubic curves through the retargeted source poses, with zero planted-foot rates.</summary>
        public static UHPAMantleReferencePose Sample(in UHPAMantlePlan p, float time)
        {
            var pose=SampleCurve(p,time);
            if(p.ReferenceDriven==0 || p.ReferencePoses.Length==0
                || math.lengthsq(p.ReferenceHipToSpine)+math.lengthsq(p.ReferenceSpineToChest)
                    +math.lengthsq(p.ReferenceChestToNeck)<=0f) return pose;
            float t=math.saturate(time);
            pose.TorsoHinge=LimitReferenceHinge(p,t,pose.Hips,pose.TorsoHinge);
            CachedTrunkVectors(p,t,out var pivot,out var rotating);
            pose.Pitch=(float)TrunkPitch(pivot,rotating,pose.TorsoHinge);
            return pose;
        }

        /// <summary>Analytic velocity of the same hip Hermite curve used by Sample, metres/second.</summary>
        public static float3 HipVelocity(in UHPAMantlePlan p,float time)
        {
            int count=p.ReferencePoses.Length;
            if(count<2||p.Duration<=0f) return float3.zero;
            float t=math.saturate(time);int i=0;
            for(;i<count-2&&t>p.ReferencePoses[i+1].Time;i++) { }
            var a=p.ReferencePoses[i];var b=p.ReferencePoses[i+1];
            var before=p.ReferencePoses[math.max(0,i-1)];var after=p.ReferencePoses[math.min(count-1,i+2)];
            float span=b.Time-a.Time;if(span<=0f) return float3.zero;
            float3 va=i==0?p.StartVelocity*p.Duration:Tangent(before.Time,before.Hips,a.Time,a.Hips,b.Time,b.Hips);
            float3 vb=i+1==count-1?p.Into*(p.ExitSpeed*p.Duration):Tangent(a.Time,a.Hips,b.Time,b.Hips,after.Time,after.Hips);
            bool atA=math.abs(a.Time-p.FirstHandContactTime)<1e-6f;
            bool atB=math.abs(b.Time-p.FirstHandContactTime)<1e-6f;
            if(atA||atB)
            {
                int k=atA?i:i+1;
                var first=p.ReferencePoses[math.max(0,k-2)];var second=p.ReferencePoses[math.max(0,k-1)];var last=p.ReferencePoses[k];
                float3 rate=IncomingTangent(first.Time,first.Hips,second.Time,second.Hips,last.Time,last.Hips);
                if(atA) va=rate;if(atB) vb=rate;
            }
            float u=math.saturate((t-a.Time)/span);
            return ((6f*u*u-6f*u)*a.Hips+(3f*u*u-4f*u+1f)*span*va
                +(-6f*u*u+6f*u)*b.Hips+(3f*u*u-2f*u)*span*vb)/(span*p.Duration);
        }

        private static UHPAMantleReferencePose SampleCurve(in UHPAMantlePlan p, float time)
        {
            float t = math.saturate(time);
            int count = p.ReferencePoses.Length;
            if (count == 0) return default;
            int i = 0;
            for (; i < count - 2 && t > p.ReferencePoses[i + 1].Time; i++) { }
            var a = p.ReferencePoses[i]; var b = p.ReferencePoses[i + 1];
            var before = p.ReferencePoses[math.max(0, i - 1)];
            var after = p.ReferencePoses[math.min(count - 1, i + 2)];
            float span = b.Time - a.Time;
            float u = math.saturate((t - a.Time) / math.max(span, 1e-6f));
            float3 ha = i == 0 ? p.StartVelocity * p.Duration : Tangent(before.Time,before.Hips,a.Time,a.Hips,b.Time,b.Hips);
            float3 hb = i + 1 == count - 1 ? p.Into * (p.ExitSpeed * p.Duration) : Tangent(a.Time,a.Hips,b.Time,b.Hips,after.Time,after.Hips);
            float3 ra = i == 0 ? float3.zero : Tangent(before.Time,before.RightSole,a.Time,a.RightSole,b.Time,b.RightSole);
            float3 rb = i + 1 == count - 1 ? float3.zero : Tangent(a.Time,a.RightSole,b.Time,b.RightSole,after.Time,after.RightSole);
            float3 la = i == 0 ? float3.zero : Tangent(before.Time,before.LeftSole,a.Time,a.LeftSole,b.Time,b.LeftSole);
            float3 lb = i + 1 == count - 1 ? float3.zero : Tangent(a.Time,a.LeftSole,b.Time,b.LeftSole,after.Time,after.LeftSole);
            float pa = i == 0 ? 0f : Tangent(before.Time,before.Pitch,a.Time,a.Pitch,b.Time,b.Pitch);
            float pb = i + 1 == count - 1 ? 0f : Tangent(a.Time,a.Pitch,b.Time,b.Pitch,after.Time,after.Pitch);
            float ppa = i == 0 ? 0f : Tangent(before.Time,before.PelvisPitch,a.Time,a.PelvisPitch,b.Time,b.PelvisPitch);
            float ppb = i + 1 == count - 1 ? 0f : Tangent(a.Time,a.PelvisPitch,b.Time,b.PelvisPitch,after.Time,after.PelvisPitch);
            float hingeA = i == 0 ? 0f : Tangent(before.Time,before.TorsoHinge,a.Time,a.TorsoHinge,b.Time,b.TorsoHinge);
            float hingeB = i + 1 == count - 1 ? 0f : Tangent(a.Time,a.TorsoHinge,b.Time,b.TorsoHinge,after.Time,after.TorsoHinge);
            bool aPlant = math.abs(a.Time - p.FirstHandContactTime) < 1e-6f;
            bool bPlant = math.abs(b.Time - p.FirstHandContactTime) < 1e-6f;
            if (aPlant || bPlant)
            {
                int plantIndex = aPlant ? i : i + 1;
                var first = p.ReferencePoses[math.max(0, plantIndex - 2)];
                var second = p.ReferencePoses[math.max(0, plantIndex - 1)];
                var plant = p.ReferencePoses[plantIndex];
                float3 hipRate = IncomingTangent(first.Time,first.Hips,second.Time,second.Hips,plant.Time,plant.Hips);
                float3 leftRate = IncomingTangent(first.Time,first.LeftSole,second.Time,second.LeftSole,plant.Time,plant.LeftSole);
                float3 rightRate = IncomingTangent(first.Time,first.RightSole,second.Time,second.RightSole,plant.Time,plant.RightSole);
                float pitchRate = IncomingTangent(first.Time,first.Pitch,second.Time,second.Pitch,plant.Time,plant.Pitch);
                float pelvisRate = IncomingTangent(first.Time,first.PelvisPitch,second.Time,second.PelvisPitch,plant.Time,plant.PelvisPitch);
                float hingeRate = IncomingTangent(first.Time,first.TorsoHinge,second.Time,second.TorsoHinge,plant.Time,plant.TorsoHinge);
                if (aPlant) { ha=hipRate; la=leftRate; ra=rightRate; pa=pitchRate; ppa=pelvisRate; hingeA=hingeRate; }
                if (bPlant) { hb=hipRate; lb=leftRate; rb=rightRate; pb=pitchRate; ppb=pelvisRate; hingeB=hingeRate; }
            }
            return new UHPAMantleReferencePose
            {
                Time = t, Hips = Hermite(a.Hips,b.Hips,ha,hb,u,span),
                RightSole = Hermite(a.RightSole,b.RightSole,ra,rb,u,span),
                LeftSole = Hermite(a.LeftSole,b.LeftSole,la,lb,u,span),
                Pitch = Hermite(a.Pitch,b.Pitch,pa,pb,u,span),
                PelvisPitch = Hermite(a.PelvisPitch,b.PelvisPitch,ppa,ppb,u,span),
                TorsoHinge = Hermite(a.TorsoHinge,b.TorsoHinge,hingeA,hingeB,u,span)
            };
        }
    }
}
