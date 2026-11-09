using UHPA.Baked;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>One retargeted HOLD I7 key. World-space positions and thigh-direction bend vectors; radians.</summary>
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
    /// RAI Institute and Boston Dynamics, HOLD (2026), I7 and I15, CC BY 4.0.
    /// https://github.com/rai-opensource/hold, revision f80b04d384d4ec8922c88deada878c88597a3cf9.
    /// Derived from I7 frames540..960 and I15 frames676..1140; mirrored so the right foot leads. Coordinates are right/up/depth,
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
        private const float HighHandApex = 104f / 464f;
        private const float HighLeadOff = 132f / 464f, HighTrailOff = 130f / 464f;
        private const float HighLeadOn = 209f / 464f, HighTrailOn = 299f / 464f;
        // I15 recovers the leading hand inboard before its sole touches; the opposite palm remains.
        private const float HighRightRelease = 179f / 464f, HighLeftRelease = 254f / 464f;
        private const float HighRecenterOff = 314f / 464f, HighRecenterOn = 404f / 464f;
        public const int KeyCount = 10;
        public const float HandPlant = 60f / 420f;
        public const float LeadOff = HandPlant;
        public const float LeadOn = 105f / 420f;
        public const float TrailOff = 75f / 420f;
        public const float TrailOn = 285f / 420f;
        public const float RightRelease = 120f / 420f;
        public const float LeftRelease = 210f / 420f;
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
            public float3 Hips, RightSole, LeftSole, RightKnee, LeftKnee, RightPalm, LeftPalm, RightReach, LeftReach, RightElbow, LeftElbow, RightArmReach, LeftArmReach;
        }
        private static SourceKey Key(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.000000000f, Hips = new float3(0.000000000f, 1.083999020f, -0.835243796f), RightSole = new float3(0.078249171f, -0.002274065f, -0.817514137f), LeftSole = new float3(-0.122997930f, 0.106573371f, -0.887113511f), RightKnee = new float3(0.012011932f, -0.509953977f, 0.075272051f), LeftKnee = new float3(-0.012069990f, -0.458333302f, 0.235898553f), RightPalm = new float3(0.206030724f, 1.157650801f, -0.442272933f), LeftPalm = new float3(-0.263394217f, 1.129893192f, -0.365963210f), RightReach = new float3(-0.037455514f, -0.978469013f, -0.037294946f), LeftReach = new float3(-0.016203949f, -0.833935655f, -0.069928978f), RightElbow = new float3(0.192715755f, -0.272917601f, 0.051096609f), LeftElbow = new float3(-0.200598110f, -0.264195713f, 0.064770872f), RightArmReach = new float3(0.050112957f, -0.407038446f, 0.277284570f), LeftArmReach = new float3(-0.126666232f, -0.406230263f, 0.317446983f), PelvisRotation = new quaternion(0.051035444f, 0.109011319f, 0.033413884f, 0.992167036f), SpineRotation = new quaternion(0.088726591f, 0.098148696f, 0.024168040f, 0.990913887f), ChestRotation = new quaternion(0.128668971f, 0.094758244f, 0.022160895f, 0.986901244f), Pitch = math.radians(8.762036659f), Pelvis = math.radians(-1.718904016f) }; // source frame 540
                case 1: return new SourceKey { T = 0.142857143f, Hips = new float3(-0.049176499f, 1.110666872f, -0.461727042f), RightSole = new float3(0.304838407f, 0.466591619f, -0.536545130f), LeftSole = new float3(-0.033488107f, 0.006394917f, -0.389786816f), RightKnee = new float3(0.433007281f, -0.189052616f, 0.206463146f), LeftKnee = new float3(0.082192952f, -0.493263709f, 0.125691921f), RightPalm = new float3(0.065849711f, 1.054148625f, 0.034528347f), LeftPalm = new float3(-0.301359383f, 1.068949464f, -0.030745399f), RightReach = new float3(0.230987442f, -0.548990215f, -0.047027693f), LeftReach = new float3(0.091319207f, -0.950666161f, -0.033444512f), RightElbow = new float3(0.185953022f, -0.266874356f, 0.091835689f), LeftElbow = new float3(-0.146631026f, -0.294327002f, -0.078135781f), RightArmReach = new float3(0.064870774f, -0.513617481f, 0.209911396f), LeftArmReach = new float3(-0.029613613f, -0.429250639f, 0.161838155f), PelvisRotation = new quaternion(0.097448552f, 0.241834364f, 0.173958713f, 0.949609544f), SpineRotation = new quaternion(0.202998538f, 0.161993264f, 0.124708859f, 0.957599852f), ChestRotation = new quaternion(0.240447893f, 0.137867370f, 0.099086895f, 0.955698272f), Pitch = math.radians(22.902116934f), Pelvis = math.radians(8.345665783f) }; // source frame 600
                case 2: return new SourceKey { T = 0.178571429f, Hips = new float3(-0.038722879f, 1.166093302f, -0.394390158f), RightSole = new float3(0.484116479f, 0.786620265f, -0.315155189f), LeftSole = new float3(-0.034186633f, 0.027041402f, -0.386978122f), RightKnee = new float3(0.445064154f, 0.118719886f, 0.231703939f), LeftKnee = new float3(0.078275463f, -0.502820706f, 0.083111473f), RightPalm = new float3(0.066954134f, 1.053696299f, 0.035067373f), LeftPalm = new float3(-0.303380895f, 1.067603805f, -0.028484129f), RightReach = new float3(0.359154199f, -0.332674971f, 0.078449710f), LeftReach = new float3(0.072962072f, -0.959761117f, -0.077518300f), RightElbow = new float3(0.182007889f, -0.279559224f, 0.054350813f), LeftElbow = new float3(-0.135141261f, -0.284967678f, -0.121509276f), RightArmReach = new float3(0.083389373f, -0.551648375f, 0.130026670f), LeftArmReach = new float3(-0.012184935f, -0.464871078f, 0.083433304f), PelvisRotation = new quaternion(0.070885463f, 0.262395469f, 0.249294336f, 0.929503202f), SpineRotation = new quaternion(0.217532273f, 0.180126861f, 0.150408397f, 0.947423526f), ChestRotation = new quaternion(0.259606689f, 0.155857428f, 0.107993811f, 0.946916134f), Pitch = math.radians(25.257502305f), Pelvis = math.radians(8.581284349f) }; // source frame 615
                case 3: return new SourceKey { T = 0.250000000f, Hips = new float3(-0.015246717f, 1.204527039f, -0.284493693f), RightSole = new float3(0.460036992f, 1.017241086f, 0.072571244f), LeftSole = new float3(-0.031796064f, 0.063138276f, -0.370301910f), RightKnee = new float3(0.301085832f, 0.298540484f, 0.293400968f), LeftKnee = new float3(0.081126776f, -0.503667188f, 0.074840081f), RightPalm = new float3(0.065272172f, 1.052976943f, 0.032640736f), LeftPalm = new float3(-0.307033215f, 1.066984387f, -0.028840315f), RightReach = new float3(0.385509147f, -0.177677277f, 0.266679367f), LeftReach = new float3(0.078424297f, -0.947410348f, -0.119349002f), RightElbow = new float3(0.179156864f, -0.286365311f, 0.011487783f), LeftElbow = new float3(-0.134637396f, -0.262527965f, -0.164882024f), RightArmReach = new float3(0.087881173f, -0.570984120f, 0.023563985f), LeftArmReach = new float3(-0.012705022f, -0.491204712f, -0.015468522f), PelvisRotation = new quaternion(0.006333777f, 0.194512670f, 0.293013687f, 0.936091707f), SpineRotation = new quaternion(0.221879404f, 0.148944697f, 0.169429219f, 0.948619390f), ChestRotation = new quaternion(0.280087551f, 0.141704303f, 0.098113129f, 0.944375279f), Pitch = math.radians(24.953208391f), Pelvis = math.radians(-0.755387044f) }; // source frame 645
                case 4: return new SourceKey { T = 0.392857143f, Hips = new float3(0.090357091f, 1.253103011f, -0.154980009f), RightSole = new float3(0.456784931f, 1.010021139f, 0.059119926f), LeftSole = new float3(-0.010786263f, 0.103271935f, -0.348451267f), RightKnee = new float3(0.262244838f, 0.210711760f, 0.390757503f), LeftKnee = new float3(-0.002359589f, -0.515125911f, 0.022426673f), RightPalm = new float3(0.182677676f, 1.113436166f, 0.458846753f), LeftPalm = new float3(-0.303373708f, 1.065370067f, -0.034971267f), RightReach = new float3(0.263382114f, -0.194182998f, 0.124893559f), LeftReach = new float3(-0.004778387f, -0.963685800f, -0.160365206f), RightElbow = new float3(0.235172745f, -0.198553794f, 0.139658201f), LeftElbow = new float3(-0.111846660f, -0.207825168f, -0.241936493f), RightArmReach = new float3(0.151363911f, -0.477488615f, 0.207896005f), LeftArmReach = new float3(-0.066790969f, -0.486988287f, -0.144351194f), PelvisRotation = new quaternion(0.106167908f, 0.072221608f, 0.266714651f, 0.955183600f), SpineRotation = new quaternion(0.346515269f, -0.006275139f, 0.169977869f, 0.922494073f), ChestRotation = new quaternion(0.403925148f, -0.033080870f, 0.139956466f, 0.903417024f), Pitch = math.radians(37.368772537f), Pelvis = math.radians(6.986352026f) }; // source frame 705
                case 5: return new SourceKey { T = 0.464285714f, Hips = new float3(0.235039646f, 1.473974665f, -0.089989628f), RightSole = new float3(0.455712040f, 1.037280072f, 0.057036367f), LeftSole = new float3(0.090321996f, 0.316269748f, -0.190639888f), RightKnee = new float3(0.160183870f, -0.108169002f, 0.478020734f), LeftKnee = new float3(-0.059566545f, -0.512105848f, 0.007915477f), RightPalm = new float3(0.159326430f, 1.120654501f, 0.513571406f), LeftPalm = new float3(-0.300750080f, 1.069297887f, -0.032683966f), RightReach = new float3(0.137420055f, -0.340607325f, 0.053663655f), LeftReach = new float3(-0.038419666f, -0.989952748f, -0.068503400f), RightElbow = new float3(0.242925668f, -0.189179158f, 0.139400889f), LeftElbow = new float3(-0.134323614f, -0.190181111f, -0.244995008f), RightArmReach = new float3(0.124198257f, -0.463221160f, 0.122379246f), LeftArmReach = new float3(-0.124727735f, -0.487779534f, -0.216219142f), PelvisRotation = new quaternion(0.287470930f, -0.132824744f, 0.244619591f, 0.916449294f), SpineRotation = new quaternion(0.542923375f, -0.150848642f, 0.276579739f, 0.778448806f), ChestRotation = new quaternion(0.583151580f, -0.189817622f, 0.315609541f, 0.724081572f), Pitch = math.radians(63.681915893f), Pelvis = math.radians(24.298210361f) }; // source frame 735
                case 6: return new SourceKey { T = 0.571428571f, Hips = new float3(0.388652261f, 1.815285371f, 0.024521999f), RightSole = new float3(0.481296361f, 1.030283305f, 0.063050849f), LeftSole = new float3(0.241616881f, 0.967759588f, -0.132220859f), RightKnee = new float3(0.000089454f, -0.395757181f, 0.330513953f), LeftKnee = new float3(-0.307555717f, -0.396049003f, 0.120074541f), RightPalm = new float3(0.151271298f, 1.116271438f, 0.529759023f), LeftPalm = new float3(-0.225440727f, 1.195815399f, 0.081556117f), RightReach = new float3(0.011694411f, -0.654101085f, -0.079057101f), LeftReach = new float3(-0.018355992f, -0.729211640f, -0.079902639f), RightElbow = new float3(0.104953815f, -0.311300159f, 0.079442746f), LeftElbow = new float3(-0.162230393f, -0.233846098f, -0.182295211f), RightArmReach = new float3(0.018411272f, -0.596990110f, 0.060036750f), LeftArmReach = new float3(-0.188305694f, -0.528064940f, -0.229627070f), PelvisRotation = new quaternion(0.436183909f, -0.292605037f, 0.125746606f, 0.841613736f), SpineRotation = new quaternion(0.672568020f, -0.251051937f, 0.287584403f, 0.633971919f), ChestRotation = new quaternion(0.708733195f, -0.254883250f, 0.340726008f, 0.562705584f), Pitch = math.radians(86.529737024f), Pelvis = math.radians(41.541649594f) }; // source frame 780
                case 7: return new SourceKey { T = 0.678571429f, Hips = new float3(0.271260329f, 1.890362383f, -0.027190060f), RightSole = new float3(0.477582913f, 1.018645219f, 0.060433971f), LeftSole = new float3(-0.016422895f, 1.019894241f, 0.207711271f), RightKnee = new float3(0.080111291f, -0.392044697f, 0.325186661f), LeftKnee = new float3(-0.263514256f, -0.314120569f, 0.312652734f), RightPalm = new float3(0.147930461f, 1.142663441f, 0.541374990f), LeftPalm = new float3(-0.330627310f, 1.447306216f, 0.121517699f), RightReach = new float3(0.105615035f, -0.733102040f, -0.017820837f), LeftReach = new float3(-0.160964568f, -0.776373141f, 0.210521361f), RightElbow = new float3(0.061874649f, -0.325343572f, 0.067508003f), LeftElbow = new float3(-0.226729220f, -0.129365917f, -0.214691785f), RightArmReach = new float3(0.018277945f, -0.621089710f, 0.078393866f), LeftArmReach = new float3(-0.271358437f, -0.425025974f, -0.205842122f), PelvisRotation = new quaternion(0.430887883f, -0.209095933f, -0.020874198f, 0.877598308f), SpineRotation = new quaternion(0.725999313f, -0.253472915f, 0.061874886f, 0.636276652f), ChestRotation = new quaternion(0.776708415f, -0.283380331f, 0.102434298f, 0.553106536f), Pitch = math.radians(86.678909232f), Pelvis = math.radians(44.124111705f) }; // source frame 825
                case 8: return new SourceKey { T = 0.821428571f, Hips = new float3(0.120472415f, 2.058832484f, 0.029971226f), RightSole = new float3(0.330312482f, 1.044090241f, 0.228713990f), LeftSole = new float3(-0.023453333f, 1.016305368f, 0.207076689f), RightKnee = new float3(0.095334778f, -0.445308543f, 0.241815650f), LeftKnee = new float3(-0.091772754f, -0.452908025f, 0.228725402f), RightPalm = new float3(0.398565686f, 1.757294968f, 0.462746110f), LeftPalm = new float3(-0.253816898f, 1.769204948f, 0.148226634f), RightReach = new float3(0.130012843f, -0.907511105f, 0.101135449f), LeftReach = new float3(-0.010766398f, -0.921583234f, 0.137039992f), RightElbow = new float3(0.249883610f, -0.221953924f, -0.050287962f), LeftElbow = new float3(-0.144107212f, -0.194809651f, -0.235619510f), RightArmReach = new float3(0.263281912f, -0.519245377f, -0.019903248f), LeftArmReach = new float3(-0.124213179f, -0.492892891f, -0.220271461f), PelvisRotation = new quaternion(0.261883615f, -0.071293846f, 0.054899314f, 0.960895533f), SpineRotation = new quaternion(0.487974015f, -0.098547535f, 0.112643710f, 0.859930892f), ChestRotation = new quaternion(0.541943238f, -0.107901083f, 0.126003069f, 0.823879912f), Pitch = math.radians(53.345022606f), Pelvis = math.radians(22.470392757f) }; // source frame 885
                case 9: return new SourceKey { T = 1.000000000f, Hips = new float3(0.195060108f, 2.117161462f, 0.238409745f), RightSole = new float3(0.330403183f, 1.012615120f, 0.256336568f), LeftSole = new float3(-0.041272026f, 1.020910673f, 0.247728045f), RightKnee = new float3(0.028135374f, -0.514429940f, 0.020819823f), LeftKnee = new float3(-0.082196365f, -0.507141277f, 0.043757399f), RightPalm = new float3(0.547105699f, 2.035304467f, 0.379937191f), LeftPalm = new float3(-0.167431978f, 2.023704893f, 0.299205263f), RightReach = new float3(0.040339108f, -0.991467768f, -0.062310646f), LeftReach = new float3(-0.119089862f, -0.979543859f, -0.056738203f), RightElbow = new float3(0.173896376f, -0.279936406f, -0.075032668f), LeftElbow = new float3(-0.147845619f, -0.274149420f, -0.131217417f), RightArmReach = new float3(0.200028394f, -0.553574893f, 0.042967541f), LeftArmReach = new float3(-0.204127881f, -0.540291266f, -0.006775552f), PelvisRotation = new quaternion(0.035395001f, -0.012122512f, 0.016989673f, 0.999155438f), SpineRotation = new quaternion(0.076148114f, -0.014935096f, 0.023587694f, 0.996705588f), ChestRotation = new quaternion(0.115376999f, -0.015988125f, 0.029022315f, 0.992768973f), Pitch = math.radians(7.240796344f), Pelvis = math.radians(-3.689142187f) }; // source frame 960
                default: return new SourceKey { T = 1.000000000f, Hips = new float3(0.195060108f, 2.117161462f, 0.238409745f), RightSole = new float3(0.330403183f, 1.012615120f, 0.256336568f), LeftSole = new float3(-0.041272026f, 1.020910673f, 0.247728045f), RightKnee = new float3(0.028135374f, -0.514429940f, 0.020819823f), LeftKnee = new float3(-0.082196365f, -0.507141277f, 0.043757399f), RightPalm = new float3(0.547105699f, 2.035304467f, 0.379937191f), LeftPalm = new float3(-0.167431978f, 2.023704893f, 0.299205263f), RightReach = new float3(0.040339108f, -0.991467768f, -0.062310646f), LeftReach = new float3(-0.119089862f, -0.979543859f, -0.056738203f), RightElbow = new float3(0.173896376f, -0.279936406f, -0.075032668f), LeftElbow = new float3(-0.147845619f, -0.274149420f, -0.131217417f), RightArmReach = new float3(0.200028394f, -0.553574893f, 0.042967541f), LeftArmReach = new float3(-0.204127881f, -0.540291266f, -0.006775552f), PelvisRotation = new quaternion(0.035395001f, -0.012122512f, 0.016989673f, 0.999155438f), SpineRotation = new quaternion(0.076148114f, -0.014935096f, 0.023587694f, 0.996705588f), ChestRotation = new quaternion(0.115376999f, -0.015988125f, 0.029022315f, 0.992768973f), Pitch = math.radians(7.240796344f), Pelvis = math.radians(-3.689142187f) }; // source frame 960
            }
        }
        private static SourceKey HighKey(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.000000000f, Hips = new float3(-0.017103902f, 1.045171498f, -1.618875629f), RightSole = new float3(0.093642513f, 0.037517401f, -2.029236083f), RightKnee = new float3(0.010890153f, -0.495429752f, -0.142456984f), RightReach = new float3(0.015566744f, -0.874595651f, -0.443847174f), RightPalm = new float3(0.311064227f, 1.023985625f, -1.432958955f), RightElbow = new float3(0.199745507f, -0.250889253f, -0.106726555f), RightArmReach = new float3(0.181549804f, -0.501384310f, 0.055772969f), LeftSole = new float3(-0.141249880f, 0.014564700f, -1.210672713f), LeftKnee = new float3(-0.021201280f, -0.440955996f, 0.266404848f), LeftReach = new float3(-0.026661626f, -0.922346827f, 0.319862751f), LeftPalm = new float3(-0.355183492f, 0.973586446f, -1.603672360f), LeftElbow = new float3(-0.124938739f, -0.242661407f, -0.199348928f), LeftArmReach = new float3(-0.164034306f, -0.510594835f, -0.072194818f), PelvisRotation = new quaternion(0.088715447f, 0.032185569f, 0.012139670f, 0.995462851f), SpineRotation = new quaternion(0.125346241f, 0.013086827f, 0.038413363f, 0.991282739f), ChestRotation = new quaternion(0.156220296f, 0.006418966f, 0.040136261f, 0.986885554f), Pitch = math.radians(11.739704198f), Pelvis = math.radians(0.666162449f) }; // I15 frame 676
                case 1: return new SourceKey { T = 0.256465517f, Hips = new float3(0.016136386f, 0.959318360f, -0.558322477f), RightSole = new float3(0.196259239f, 0.008634927f, -0.567625139f), RightKnee = new float3(0.106774935f, -0.444807069f, 0.237926484f), RightReach = new float3(0.070998530f, -0.832230641f, -0.050600326f), RightPalm = new float3(0.501027869f, 1.482565230f, 0.017472762f), RightElbow = new float3(0.335876325f, 0.004137390f, 0.037472903f), RightArmReach = new float3(0.237463851f, 0.010971834f, 0.319879044f), LeftSole = new float3(-0.096688457f, 0.011424568f, -0.533394991f), LeftKnee = new float3(0.095936343f, -0.458095885f, 0.216350655f), LeftReach = new float3(-0.029466912f, -0.831976994f, -0.064917251f), LeftPalm = new float3(-0.278765422f, 1.489459654f, -0.024114090f), LeftElbow = new float3(-0.337867206f, -0.002089251f, -0.008696451f), LeftArmReach = new float3(-0.194946237f, 0.022544930f, 0.252936320f), PelvisRotation = new quaternion(0.135280644f, 0.138734637f, -0.022796048f, 0.980781417f), SpineRotation = new quaternion(0.252298074f, 0.112743488f, -0.040010821f, 0.960225870f), ChestRotation = new quaternion(0.218508073f, 0.105649749f, -0.024641959f, 0.969786124f), Pitch = math.radians(22.284688738f), Pelvis = math.radians(5.567158655f) }; // I15 frame 795
                case 2: return new SourceKey { T = 0.321120690f, Hips = new float3(0.035953782f, 1.529218606f, -0.331945991f), RightSole = new float3(0.147649285f, 0.450306010f, -0.461397455f), RightKnee = new float3(0.106048759f, -0.502381250f, 0.047222530f), RightReach = new float3(0.042627948f, -0.954950921f, -0.113348916f), RightPalm = new float3(0.506464639f, 1.484238642f, 0.030391398f), RightElbow = new float3(0.268254410f, -0.116176124f, -0.169637620f), RightArmReach = new float3(0.237899049f, -0.381830788f, -0.035506697f), LeftSole = new float3(-0.017494189f, 0.438864775f, -0.372842796f), LeftKnee = new float3(0.075888235f, -0.500685926f, 0.097045385f), LeftReach = new float3(0.034185930f, -0.945783899f, -0.089430908f), LeftPalm = new float3(-0.266522681f, 1.502047217f, -0.014688189f), LeftElbow = new float3(-0.254001153f, -0.076834807f, -0.209318105f), LeftArmReach = new float3(-0.187349018f, -0.332802636f, -0.069593675f), PelvisRotation = new quaternion(0.274882442f, 0.172772609f, 0.011684485f, 0.945755117f), SpineRotation = new quaternion(0.439616916f, 0.132957428f, 0.000502521f, 0.888289951f), ChestRotation = new quaternion(0.477190045f, 0.104201671f, 0.030839801f, 0.872055376f), Pitch = math.radians(46.461381893f), Pelvis = math.radians(22.323227342f) }; // I15 frame 825
                case 3: return new SourceKey { T = 0.385775862f, Hips = new float3(-0.014479376f, 1.838356627f, -0.229923104f), RightSole = new float3(0.362971113f, 1.460026245f, -0.282964474f), RightKnee = new float3(0.468527115f, 0.061274513f, 0.206375879f), RightReach = new float3(0.235208214f, -0.293889457f, -0.026101087f), RightPalm = new float3(0.408419479f, 1.514681565f, 0.028207602f), RightElbow = new float3(0.191632986f, -0.250030738f, -0.122456813f), RightArmReach = new float3(0.231775467f, -0.540058483f, -0.183754782f), LeftSole = new float3(-0.073675686f, 0.681344391f, -0.206994302f), LeftKnee = new float3(0.046255556f, -0.512714054f, 0.029119581f), LeftReach = new float3(0.044616542f, -0.990548335f, -0.050230332f), LeftPalm = new float3(-0.278216733f, 1.503989166f, -0.001869391f), LeftElbow = new float3(-0.205083125f, -0.214507122f, -0.161746249f), LeftArmReach = new float3(-0.185368649f, -0.510425640f, -0.200842575f), PelvisRotation = new quaternion(0.313832775f, 0.257155665f, 0.135350128f, 0.903913877f), SpineRotation = new quaternion(0.506693892f, 0.211352460f, 0.045286569f, 0.834590057f), ChestRotation = new quaternion(0.553423712f, 0.172263758f, 0.060091221f, 0.812672405f), Pitch = math.radians(55.742709075f), Pelvis = math.radians(31.024892342f) }; // I15 frame 855
                case 4: return new SourceKey { T = 0.450431034f, Hips = new float3(0.094605265f, 1.930848926f, -0.178589156f), RightSole = new float3(0.435439095f, 1.450270883f, -0.022482232f), RightKnee = new float3(0.295275727f, -0.054572869f, 0.419162587f), RightReach = new float3(0.227165636f, -0.401723261f, 0.088296578f), RightPalm = new float3(0.141037508f, 1.511758527f, 0.300695662f), RightElbow = new float3(0.126826229f, -0.289047170f, -0.120834943f), RightArmReach = new float3(0.006231733f, -0.539189955f, -0.009612159f), LeftSole = new float3(0.092718060f, 0.799733747f, -0.203496127f), LeftKnee = new float3(0.040435084f, -0.514009157f, 0.004776792f), LeftReach = new float3(0.081569969f, -0.983044957f, -0.108968693f), LeftPalm = new float3(-0.280734479f, 1.504049421f, -0.009603742f), LeftElbow = new float3(-0.169885438f, -0.214928629f, -0.197936517f), LeftArmReach = new float3(-0.168097697f, -0.511167365f, -0.239462025f), PelvisRotation = new quaternion(0.333972184f, 0.080977568f, 0.185944179f, 0.920505283f), SpineRotation = new quaternion(0.576527334f, 0.067594929f, 0.150498123f, 0.800248382f), ChestRotation = new quaternion(0.625753257f, 0.041627990f, 0.163934296f, 0.761462749f), Pitch = math.radians(66.342135514f), Pelvis = math.radians(32.394913092f) }; // I15 frame 885
                case 5: return new SourceKey { T = 0.515086207f, Hips = new float3(0.229679385f, 2.074886470f, -0.137019333f), RightSole = new float3(0.440923475f, 1.449771964f, -0.017744611f), RightKnee = new float3(0.164542527f, -0.253159374f, 0.417970472f), RightReach = new float3(0.084077788f, -0.534552949f, 0.032007032f), RightPalm = new float3(0.136653456f, 1.490553266f, 0.329654448f), RightElbow = new float3(0.140091947f, -0.294788233f, -0.087797416f), RightArmReach = new float3(-0.017838142f, -0.544571793f, -0.041416248f), LeftSole = new float3(0.138654953f, 0.950652413f, -0.249077734f), LeftKnee = new float3(-0.061225150f, -0.511250719f, 0.027155301f), LeftReach = new float3(-0.017094980f, -0.969227243f, -0.124286857f), LeftPalm = new float3(-0.275054121f, 1.509920984f, -0.007940095f), LeftElbow = new float3(-0.177194852f, -0.207015962f, -0.199951540f), LeftArmReach = new float3(-0.201968373f, -0.499339979f, -0.258414305f), PelvisRotation = new quaternion(0.451016439f, -0.060412951f, 0.190455871f, 0.869862638f), SpineRotation = new quaternion(0.679144238f, -0.053656456f, 0.234931950f, 0.693318879f), ChestRotation = new quaternion(0.709780652f, -0.075916496f, 0.257631311f, 0.651209812f), Pitch = math.radians(83.882779225f), Pelvis = math.radians(45.343246228f) }; // I15 frame 915
                case 6: return new SourceKey { T = 0.579741379f, Hips = new float3(0.273873734f, 2.217166916f, -0.117635652f), RightSole = new float3(0.464153159f, 1.449145350f, -0.017982606f), RightKnee = new float3(0.141812216f, -0.336823401f, 0.363734133f), RightReach = new float3(0.058192606f, -0.661220492f, 0.013878472f), RightPalm = new float3(0.183711261f, 1.565255782f, 0.382421778f), RightElbow = new float3(0.083912495f, -0.327219226f, 0.010977869f), RightArmReach = new float3(-0.017704621f, -0.607765061f, -0.010304738f), LeftSole = new float3(0.227976392f, 1.593594829f, -0.166998666f), LeftKnee = new float3(-0.205987996f, -0.308194040f, 0.358397275f), LeftReach = new float3(0.070634647f, -0.486440130f, 0.002963820f), LeftPalm = new float3(-0.222033946f, 1.622989981f, 0.079922697f), LeftElbow = new float3(-0.188348943f, -0.243142513f, -0.140145054f), LeftArmReach = new float3(-0.208082625f, -0.531724127f, -0.216408983f), PelvisRotation = new quaternion(0.434716444f, -0.092024711f, 0.092969220f, 0.891016156f), SpineRotation = new quaternion(0.685366252f, -0.094104970f, 0.197050252f, 0.694685939f), ChestRotation = new quaternion(0.718192203f, -0.108101908f, 0.225136065f, 0.649482632f), Pitch = math.radians(82.248690981f), Pelvis = math.radians(41.842802422f) }; // I15 frame 945
                case 7: return new SourceKey { T = 0.644396552f, Hips = new float3(0.192035231f, 2.218812806f, -0.067547241f), RightSole = new float3(0.456719381f, 1.451768416f, -0.018719700f), RightKnee = new float3(0.192002008f, -0.338901147f, 0.337852732f), RightReach = new float3(0.126675249f, -0.652064172f, -0.025858733f), RightPalm = new float3(0.206206141f, 1.665559184f, 0.508467263f), RightElbow = new float3(0.104641327f, -0.318845941f, 0.040270349f), RightArmReach = new float3(0.051781484f, -0.612005216f, 0.067627781f), LeftSole = new float3(-0.004584355f, 1.446750471f, 0.195236960f), LeftKnee = new float3(-0.195432741f, -0.232304312f, 0.416778092f), LeftReach = new float3(-0.061076478f, -0.656441143f, 0.225255147f), LeftPalm = new float3(-0.262486694f, 1.692809533f, 0.309920003f), LeftElbow = new float3(-0.193755459f, -0.267801659f, -0.070536058f), LeftArmReach = new float3(-0.195507539f, -0.566442640f, -0.053347456f), PelvisRotation = new quaternion(0.341866295f, -0.081519409f, 0.034103350f, 0.935584835f), SpineRotation = new quaternion(0.619839084f, -0.094494066f, 0.149731908f, 0.764493778f), ChestRotation = new quaternion(0.654196798f, -0.107477952f, 0.178234068f, 0.727122862f), Pitch = math.radians(69.784917517f), Pelvis = math.radians(30.424190476f) }; // I15 frame 975
                case 8: return new SourceKey { T = 0.773706897f, Hips = new float3(0.152433803f, 2.462593458f, 0.064168376f), RightSole = new float3(0.310414660f, 1.449134330f, 0.304216050f), RightKnee = new float3(0.087673165f, -0.431608771f, 0.268124061f), RightReach = new float3(0.063460931f, -0.903000361f, 0.159365464f), RightPalm = new float3(0.519434576f, 2.229555923f, 0.442882736f), RightElbow = new float3(0.247135942f, -0.209679090f, -0.095878817f), RightArmReach = new float3(0.278556017f, -0.500271480f, -0.032209400f), LeftSole = new float3(-0.009349108f, 1.450177921f, 0.194354829f), LeftKnee = new float3(-0.093356445f, -0.440953747f, 0.250414844f), LeftReach = new float3(-0.018739984f, -0.891179029f, 0.088074846f), LeftPalm = new float3(-0.239366125f, 2.165521110f, 0.296098362f), LeftElbow = new float3(-0.195677898f, -0.225051921f, -0.159047274f), LeftArmReach = new float3(-0.195875407f, -0.523158833f, -0.134204104f), PelvisRotation = new quaternion(0.257291448f, -0.014950460f, 0.036562195f, 0.965526178f), SpineRotation = new quaternion(0.462467424f, -0.006765405f, 0.090267767f, 0.882003311f), ChestRotation = new quaternion(0.513488381f, -0.004300232f, 0.102858663f, 0.851898636f), Pitch = math.radians(49.725257123f), Pelvis = math.radians(20.328077253f) }; // I15 frame 1035
                case 9: return new SourceKey { T = 1.000000000f, Hips = new float3(0.146384048f, 2.549858946f, 0.315778122f), RightSole = new float3(0.313885489f, 1.445271525f, 0.302652950f), RightKnee = new float3(0.039262007f, -0.513718735f, -0.020366231f), RightReach = new float3(0.069387129f, -0.992128901f, -0.089942708f), RightPalm = new float3(0.488789664f, 2.465587584f, 0.462446472f), RightElbow = new float3(0.152438205f, -0.300451892f, -0.026935045f), RightArmReach = new float3(0.173572832f, -0.563953385f, 0.113083682f), LeftSole = new float3(-0.078969835f, 1.447392857f, 0.304083640f), LeftKnee = new float3(-0.063083239f, -0.511745549f, -0.000474604f), LeftReach = new float3(-0.103069433f, -0.988006582f, -0.079222486f), LeftPalm = new float3(-0.199754013f, 2.472358958f, 0.413697620f), LeftElbow = new float3(-0.157233882f, -0.289269108f, -0.076388033f), LeftArmReach = new float3(-0.202056358f, -0.540917297f, 0.079011735f), PelvisRotation = new quaternion(0.019202258f, 0.002707222f, 0.005530931f, 0.999796656f), SpineRotation = new quaternion(0.018942570f, 0.009039191f, 0.002573987f, 0.999776398f), ChestRotation = new quaternion(0.028218869f, 0.011241080f, 0.003492079f, 0.999532460f), Pitch = math.radians(-0.319202175f), Pelvis = math.radians(-7.296377308f) }; // I15 frame 1140
                default: return HighKey(9);
            }
        }
        private const int HighBoundaryCount = 10;
        private static SourceKey HighBoundary(int i)
        {
            switch (i)
            {
                case 0: return new SourceKey { T = 0.159482759f, Hips = new float3(0.000000000f, 1.019182019f, -0.971885494f), RightSole = new float3(0.108620161f, 0.006579584f, -0.849638427f), RightKnee = new float3(0.027982207f, -0.455852159f, 0.239330384f), RightReach = new float3(0.007577660f, -0.902996337f, 0.054207631f), RightPalm = new float3(0.321240620f, 1.395528351f, -0.429109265f), RightElbow = new float3(0.284145628f, -0.159337155f, 0.090039854f), RightArmReach = new float3(0.173884370f, -0.130072240f, 0.366573709f), LeftSole = new float3(-0.142272861f, 0.033453518f, -1.210139095f), LeftKnee = new float3(-0.039401291f, -0.510362283f, 0.061976650f), LeftReach = new float3(-0.041456982f, -0.848455815f, -0.284885330f), LeftPalm = new float3(-0.220653688f, 1.413341291f, -0.309310593f), LeftElbow = new float3(-0.231430781f, -0.164933267f, 0.182950959f), LeftArmReach = new float3(-0.073899323f, -0.091899922f, 0.426538567f), PelvisRotation = new quaternion(0.098345035f, 0.036824663f, 0.025245147f, 0.994150331f), SpineRotation = new quaternion(0.151054045f, 0.074752460f, 0.041008589f, 0.984841632f), ChestRotation = new quaternion(0.131611919f, 0.086403302f, 0.043714503f, 0.986560598f), Pitch = math.radians(13.128531776f), Pelvis = math.radians(1.829125283f) }; // I15 frame 750
                case 1: return new SourceKey { T = 0.224137931f, Hips = new float3(0.018360561f, 1.106225090f, -0.712646828f), RightSole = new float3(0.170479499f, 0.109387105f, -0.667752976f), RightKnee = new float3(0.090545252f, -0.440072977f, 0.252983319f), RightReach = new float3(0.057482566f, -0.865751737f, 0.024227669f), RightPalm = new float3(0.480161181f, 1.506979246f, -0.010536380f), RightElbow = new float3(0.298051245f, -0.054429669f, 0.149790215f), RightArmReach = new float3(0.266911854f, -0.099808100f, 0.443824379f), LeftSole = new float3(-0.109722789f, 0.089120998f, -0.631189545f), LeftKnee = new float3(0.021870643f, -0.456878427f, 0.238006314f), LeftReach = new float3(-0.039026602f, -0.886500915f, 0.022737323f), LeftPalm = new float3(-0.278556569f, 1.497424464f, -0.016057122f), LeftElbow = new float3(-0.290730579f, -0.116668166f, 0.126879911f), LeftArmReach = new float3(-0.188959349f, -0.084482009f, 0.406328692f), PelvisRotation = new quaternion(0.111456442f, 0.096383176f, -0.001892383f, 0.989082486f), SpineRotation = new quaternion(0.223408104f, 0.098087408f, -0.009590058f, 0.969729710f), ChestRotation = new quaternion(0.210687667f, 0.094610733f, 0.021963501f, 0.972716362f), Pitch = math.radians(20.024386990f), Pelvis = math.radians(3.161631673f) }; // I15 frame 780
                case 2: return new SourceKey { T = 0.280172414f, Hips = new float3(0.045484370f, 1.095838195f, -0.425884003f), RightSole = new float3(0.193284877f, 0.029402289f, -0.565054162f), RightKnee = new float3(0.053110295f, -0.509107249f, 0.062067164f), RightReach = new float3(0.047351765f, -0.938578649f, -0.161865531f), RightPalm = new float3(0.507531439f, 1.477738300f, 0.006890572f), RightElbow = new float3(0.315650269f, -0.073458721f, -0.095932092f), RightArmReach = new float3(0.231936634f, -0.123629861f, 0.186839613f), LeftSole = new float3(-0.095854629f, 0.035209326f, -0.528705071f), LeftKnee = new float3(0.026271858f, -0.510356848f, 0.068621459f), LeftReach = new float3(-0.060661653f, -0.924573572f, -0.166945443f), LeftPalm = new float3(-0.276658971f, 1.492646186f, -0.034297708f), LeftElbow = new float3(-0.297089190f, -0.037029565f, -0.156847272f), LeftArmReach = new float3(-0.186240620f, -0.100940924f, 0.113546673f), PelvisRotation = new quaternion(0.144820451f, 0.137059023f, 0.002658150f, 0.979915708f), SpineRotation = new quaternion(0.262858257f, 0.128197510f, -0.007558362f, 0.956249866f), ChestRotation = new quaternion(0.265520118f, 0.127094167f, -0.010408571f, 0.955634764f), Pitch = math.radians(24.762240441f), Pelvis = math.radians(7.063679335f) }; // I15 frame 806
                case 3: return new SourceKey { T = 0.284482759f, Hips = new float3(0.051878871f, 1.145014694f, -0.405744103f), RightSole = new float3(0.193068013f, 0.047263263f, -0.560730391f), RightKnee = new float3(0.041344202f, -0.513723146f, 0.015569635f), RightReach = new float3(0.043552831f, -0.965111604f, -0.160124069f), RightPalm = new float3(0.506048191f, 1.476956866f, 0.001832049f), RightElbow = new float3(0.301555465f, -0.086129087f, -0.126017159f), RightArmReach = new float3(0.230605880f, -0.168365292f, 0.152709080f), LeftSole = new float3(-0.094249546f, 0.050692162f, -0.522360959f), LeftKnee = new float3(0.009359659f, -0.514328996f, 0.035232203f), LeftReach = new float3(-0.064024593f, -0.951576203f, -0.159842981f), LeftPalm = new float3(-0.275837781f, 1.495033689f, -0.034363320f), LeftElbow = new float3(-0.282710754f, -0.043567726f, -0.180029789f), LeftArmReach = new float3(-0.182616929f, -0.138355656f, 0.085453596f), PelvisRotation = new quaternion(0.157083214f, 0.134647439f, 0.006945232f, 0.978338742f), SpineRotation = new quaternion(0.273212925f, 0.128742947f, 0.002012299f, 0.953297384f), ChestRotation = new quaternion(0.284793214f, 0.127982020f, -0.000512210f, 0.950006929f), Pitch = math.radians(26.386627913f), Pelvis = math.radians(8.537175777f) }; // I15 frame 808
                case 4: return new SourceKey { T = 0.375000000f, Hips = new float3(-0.021429922f, 1.812600686f, -0.233303850f), RightSole = new float3(0.306658176f, 1.326429743f, -0.326575954f), RightKnee = new float3(0.484554493f, -0.060692797f, 0.165488835f), RightReach = new float3(0.202544656f, -0.390102052f, -0.050346033f), RightPalm = new float3(0.446302542f, 1.511446545f, 0.031702420f), RightElbow = new float3(0.199689903f, -0.250859815f, -0.106899665f), RightArmReach = new float3(0.256192406f, -0.539673825f, -0.160554931f), LeftSole = new float3(-0.053199641f, 0.660416662f, -0.193735380f), LeftKnee = new float3(0.058398205f, -0.511443757f, 0.029633770f), LeftReach = new float3(0.063943302f, -0.989937515f, -0.045450660f), LeftPalm = new float3(-0.265459920f, 1.503591668f, -0.000433067f), LeftElbow = new float3(-0.209753492f, -0.213508913f, -0.157008468f), LeftArmReach = new float3(-0.183451847f, -0.510451433f, -0.181874435f), PelvisRotation = new quaternion(0.301161503f, 0.267493165f, 0.109945505f, 0.908658980f), SpineRotation = new quaternion(0.485667368f, 0.215506115f, 0.020697629f, 0.846909636f), ChestRotation = new quaternion(0.531945054f, 0.175963113f, 0.036549000f, 0.827487530f), Pitch = math.radians(52.596346968f), Pelvis = math.radians(28.692849073f) }; // I15 frame 850
                case 5: return new SourceKey { T = 0.385775862f, Hips = new float3(-0.014479376f, 1.838356627f, -0.229923104f), RightSole = new float3(0.362971113f, 1.460026245f, -0.282964474f), RightKnee = new float3(0.468527115f, 0.061274513f, 0.206375879f), RightReach = new float3(0.235208214f, -0.293889457f, -0.026101087f), RightPalm = new float3(0.408419479f, 1.514681565f, 0.028207602f), RightElbow = new float3(0.191632986f, -0.250030738f, -0.122456813f), RightArmReach = new float3(0.231775467f, -0.540058483f, -0.183754782f), LeftSole = new float3(-0.073675686f, 0.681344391f, -0.206994302f), LeftKnee = new float3(0.046255556f, -0.512714054f, 0.029119581f), LeftReach = new float3(0.044616542f, -0.990548335f, -0.050230332f), LeftPalm = new float3(-0.278216733f, 1.503989166f, -0.001869391f), LeftElbow = new float3(-0.205083125f, -0.214507122f, -0.161746249f), LeftArmReach = new float3(-0.185368649f, -0.510425640f, -0.200842575f), PelvisRotation = new quaternion(0.313832775f, 0.257155665f, 0.135350128f, 0.903913877f), SpineRotation = new quaternion(0.506693892f, 0.211352460f, 0.045286569f, 0.834590057f), ChestRotation = new quaternion(0.553423712f, 0.172263758f, 0.060091221f, 0.812672405f), Pitch = math.radians(55.742709075f), Pelvis = math.radians(31.024892342f) }; // I15 frame 855
                case 6: return new SourceKey { T = 0.482758621f, Hips = new float3(0.166201443f, 1.970606046f, -0.159094266f), RightSole = new float3(0.437804071f, 1.451034076f, -0.015336931f), RightKnee = new float3(0.231403715f, -0.135795032f, 0.440312681f), RightReach = new float3(0.146885528f, -0.433274636f, 0.067502733f), RightPalm = new float3(0.131890776f, 1.480037670f, 0.327432471f), RightElbow = new float3(0.144414121f, -0.286889631f, -0.105229005f), RightArmReach = new float3(0.003446610f, -0.538588386f, -0.026103469f), LeftSole = new float3(0.103551837f, 0.830321548f, -0.208895962f), LeftKnee = new float3(-0.004037721f, -0.515541143f, -0.008015865f), LeftReach = new float3(0.010186899f, -0.990676318f, -0.101122908f), LeftPalm = new float3(-0.277697667f, 1.503873292f, -0.007019738f), LeftElbow = new float3(-0.170434528f, -0.200151001f, -0.212428554f), LeftArmReach = new float3(-0.170916570f, -0.497499846f, -0.245114712f), PelvisRotation = new quaternion(0.399470744f, -0.002736580f, 0.185442752f, 0.897789854f), SpineRotation = new quaternion(0.621145021f, -0.025464842f, 0.183275527f, 0.761538237f), ChestRotation = new quaternion(0.659733903f, -0.055174093f, 0.200319345f, 0.722204373f), Pitch = math.radians(73.197727515f), Pelvis = math.radians(39.324320026f) }; // I15 frame 900
                case 7: return new SourceKey { T = 0.547413793f, Hips = new float3(0.273851492f, 2.169925449f, -0.125865098f), RightSole = new float3(0.449674673f, 1.448010014f, -0.018265959f), RightKnee = new float3(0.132230662f, -0.320824918f, 0.381378619f), RightReach = new float3(0.046621567f, -0.627000976f, 0.015930948f), RightPalm = new float3(0.147036673f, 1.519058843f, 0.345664315f), RightElbow = new float3(0.105700644f, -0.319651379f, -0.029742431f), RightArmReach = new float3(-0.043529778f, -0.578833283f, -0.036064974f), LeftSole = new float3(0.190526941f, 1.295341849f, -0.304616336f), LeftKnee = new float3(-0.167589525f, -0.441316260f, 0.207405248f), LeftReach = new float3(0.041515455f, -0.727288648f, -0.122927306f), LeftPalm = new float3(-0.250266246f, 1.541820308f, 0.008082878f), LeftElbow = new float3(-0.179254217f, -0.231944463f, -0.168237730f), LeftArmReach = new float3(-0.221807716f, -0.513147751f, -0.260967789f), PelvisRotation = new quaternion(0.470125838f, -0.082942346f, 0.165774927f, 0.862914212f), SpineRotation = new quaternion(0.699470068f, -0.063424424f, 0.260069944f, 0.662633074f), ChestRotation = new quaternion(0.725608850f, -0.074337485f, 0.284365660f, 0.622175141f), Pitch = math.radians(88.238278252f), Pelvis = math.radians(47.192389320f) }; // I15 frame 930
                case 8: return new SourceKey { T = 0.676724138f, Hips = new float3(0.145360928f, 2.266421262f, -0.038254862f), RightSole = new float3(0.450514807f, 1.469677285f, -0.017864536f), RightKnee = new float3(0.191759242f, -0.352863500f, 0.323386721f), RightReach = new float3(0.178950164f, -0.674236379f, -0.038801208f), RightPalm = new float3(0.287293137f, 1.756192663f, 0.523282705f), RightElbow = new float3(0.171286529f, -0.290323219f, 0.024649454f), RightArmReach = new float3(0.150580564f, -0.586564029f, 0.060671649f), LeftSole = new float3(-0.010460952f, 1.446090746f, 0.193438905f), LeftKnee = new float3(-0.146399666f, -0.283783727f, 0.404842143f), LeftReach = new float3(-0.017338650f, -0.701212400f, 0.195745866f), LeftPalm = new float3(-0.236746677f, 1.758929520f, 0.382505760f), LeftElbow = new float3(-0.181023641f, -0.272349141f, -0.085385178f), LeftArmReach = new float3(-0.140315435f, -0.558172859f, -0.007074276f), PelvisRotation = new quaternion(0.335461380f, -0.058816295f, 0.040046698f, 0.939362852f), SpineRotation = new quaternion(0.612670888f, -0.070512211f, 0.141702772f, 0.774327280f), ChestRotation = new quaternion(0.651348941f, -0.084067559f, 0.170427874f, 0.734596176f), Pitch = math.radians(68.889055530f), Pelvis = math.radians(29.647515806f) }; // I15 frame 990
                case 9: return new SourceKey { T = 0.870689655f, Hips = new float3(0.195204680f, 2.532732802f, 0.217102618f), RightSole = new float3(0.320277368f, 1.442974180f, 0.303558091f), RightKnee = new float3(0.026370012f, -0.504121495f, 0.105020797f), RightReach = new float3(0.027130520f, -0.978071356f, 0.005042565f), RightPalm = new float3(0.558192595f, 2.427234378f, 0.379284433f), RightElbow = new float3(0.192518016f, -0.260252121f, -0.097159092f), RightArmReach = new float3(0.212820224f, -0.550758107f, -0.028755543f), LeftSole = new float3(-0.072413438f, 1.455740159f, 0.307805216f), LeftKnee = new float3(-0.103371955f, -0.490991788f, 0.118762497f), LeftReach = new float3(-0.149060212f, -0.963853922f, 0.024217903f), LeftPalm = new float3(-0.150625391f, 2.422860323f, 0.278208130f), LeftElbow = new float3(-0.150825430f, -0.249209759f, -0.171407200f), LeftArmReach = new float3(-0.191464175f, -0.531556262f, -0.081330024f), PelvisRotation = new quaternion(0.086334070f, -0.021591786f, 0.012335344f, 0.995955854f), SpineRotation = new quaternion(0.180527016f, -0.020314761f, 0.012926603f, 0.983275246f), ChestRotation = new quaternion(0.216554833f, -0.021860163f, 0.031659939f, 0.975512063f), Pitch = math.radians(17.023610203f), Pelvis = math.radians(0.443886255f) }; // I15 frame 1080
                default: return HighBoundary(9);
            }
        }

        /// <summary>Controller standoff corresponding to the measured first hip key, bounded by the
        /// existing face probe reach. This aligns the showcase walk with the clip without changing close-entry API tests.</summary>
        public static float ApproachStandoff(in UHPABodyData body, float capsuleRadius)
        {
            float measured = -Key(0).Hips.z * body.MinimumLegReach + body.HipsReference.z;
            float probeReach = math.max(0f, capsuleRadius) + UHPAMantleQuery.FaceReachFraction * body.MinimumLegReach;
            return math.clamp(measured, math.max(0f, capsuleRadius), probeReach);
        }

        public static float Duration(in UHPABodyData body)
            => SourceDuration * math.sqrt(math.max(body.MinimumLegReach, 1e-4f) / SourceLegLength);

        public static float HeightBlend(float heightOverLeg)
            => math.saturate((heightOverLeg - SourceHeightOverLeg) / (HighHeightOverLeg - SourceHeightOverLeg));
        private static float Blend(in UHPAMantlePlan p) => HeightBlend(p.Height / p.ReferenceLegLength);
        private static float MeasuredHeight(in UHPAMantlePlan p) => math.lerp(SourceHeightOverLeg, HighHeightOverLeg, Blend(p));
        public static float Duration(in UHPABodyData body, float height)
            => math.lerp(SourceDuration, HighDuration, HeightBlend(height / body.MinimumLegReach))
                * math.sqrt(math.max(body.MinimumLegReach, 1e-4f) / SourceLegLength);
        /// <summary>Measured preplant hand apex: I7 f570, I15 f780, blended in their normalized clocks.</summary>
        public static float HandReachApex(in UHPAMantlePlan p) => math.lerp(30f / 420f, HighHandApex, Blend(p));
        public static float RecenterOff(in UHPAMantlePlan p) => math.lerp(LeadRecenterOff, HighRecenterOff, Blend(p));
        public static float RecenterOn(in UHPAMantlePlan p) => math.lerp(LeadRecenterOn, HighRecenterOn, Blend(p));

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
            p.Duration = Duration(body, p.Height);
            float blend = Blend(p);
            p.Times = new UHPAMantleTimes
            {
                HandPlant = math.lerp(HandPlant, HighHandPlant, blend),
                LeadOff = math.lerp(LeadOff, HighLeadOff, blend), LeadOn = math.lerp(LeadOn, HighLeadOn, blend),
                KneeOn = math.lerp(LeadOn, HighLeadOn, blend), KneeOff = math.lerp(LeadOn, HighLeadOn, blend),
                TrailOff = math.lerp(TrailOff, HighTrailOff, blend), TrailOn = math.lerp(TrailOn, HighTrailOn, blend),
                LeftRelease = math.lerp(LeftRelease, HighLeftRelease, blend), RightRelease = math.lerp(RightRelease, HighRightRelease, blend)
            };
            p.HipStandHeight = p.EdgePoint.y + StandingHipHeight(body, s);
            p.LeadLanding = Neutral(p, body, s, false);
            p.TrailLanding = Neutral(p, body, s, true);

            p.ReferenceLeadPlant = p.EdgePoint + p.Right * (p.Lateral + Source(p, p.Times.LeadOn).RightSole.x * l);
            quaternion leadRotation = GaitMath.FootRotation(p.Rotation, body.RightLeg, p.TopNormal, s);
            float3 leadOffset = SoleOffset(body.RightLeg, leadRotation);
            quaternion sole = math.mul(leadRotation, math.inverse(body.RightLeg.EndRotationInRoot));
            float heel = 0f, inward = 0f;
            for (int k = 0; k < 4; k++)
            {
                float3 point = leadOffset + math.rotate(sole, FootClearance.SoleOffset(body.RightLeg, s.FootLengthHeightFraction * body.Height, k));
                heel = math.max(heel, -math.dot(point, p.Into));
                inward = math.max(inward, -math.dot(point, p.Right));
            }
            // The source toe/edge contact is moved just far enough to put the complete calibrated sole on top.
            p.ReferenceLeadPlant += p.Into * (heel + ContactMargin * l);
            float outsideHand = math.dot(Palm(p, p.Times.LeadOn, false) - p.EdgePoint, p.Right) + inward
                + CrawlContact.PalmDepth(body.RightArm, body, s) + ContactMargin * l;
            float lateral = math.dot(p.ReferenceLeadPlant - p.EdgePoint, p.Right);
            if (lateral < outsideHand) p.ReferenceLeadPlant += p.Right * (outsideHand - lateral);
            p.ReferenceLeadPlant = GaitMath.Project(p.ReferenceLeadPlant, p.EdgePoint, p.TopNormal);
            // The recorded trailing touchdown is retargeted to the final gait stance. It stays planted there.
            p.PeakPitch = math.radians(86.678909f);
            p.PeakPitchTime = p.Times.TrailOn;
            var poses = new UHPAMantleReferencePoses();
            // Union of both measured pose schedules and contact boundaries. Sorting samples is clip
            // construction, not a candidate-pose or clearance search; every sample is retained once.
            var times = new FixedList512Bytes<float>();
            for (int i = 0; i < KeyCount; i++)
            {
                AddTime(ref times, PlanTime(p, Key(i).T, false));
                if (blend > 0f) AddTime(ref times, PlanTime(p, HighKey(i).T, true));
            }
            if (blend > 0f)
                for (int i = 0; i < HighBoundaryCount; i++)
                    if (math.abs(HighBoundary(i).T - HighHandApex) > 1e-6f)
                        AddTime(ref times, PlanTime(p, HighBoundary(i).T, true));
            AddTime(ref times, PlanTime(p, 30f / 420f, false));
            // Exact contact clocks come LAST: they must replace a numerically adjacent mapped source
            // knot, otherwise a one-ULP-after-release sample can skip that key's planted-arm adaptation.
            AddTime(ref times, p.Times.HandPlant);
            AddTime(ref times, p.Times.LeadOff); AddTime(ref times, p.Times.TrailOff);
            AddTime(ref times, math.lerp(p.Times.LeadOff, p.Times.LeadOn, .8f));
            AddTime(ref times, math.lerp(p.Times.TrailOff, p.Times.TrailOn, .8f));
            AddTime(ref times, p.Times.LeadOn); AddTime(ref times, p.Times.TrailOn);
            AddTime(ref times, p.Times.LeftRelease); AddTime(ref times, p.Times.RightRelease);
            AddTime(ref times, RecenterOff(p)); AddTime(ref times, RecenterOn(p));
            for (int i = 0; i < times.Length; i++) AddPose(ref poses, p, body, s, times[i]);
            p.ReferencePoses = poses;
            p.Hip0 = LegacyKey(p, 0f);
            p.Hip1 = LegacyKey(p, p.Times.HandPlant);
            p.Hip2 = LegacyKey(p, p.Times.LeadOn);
            p.Hip3 = LegacyKey(p, p.Times.TrailOn);
            p.Hip4 = LegacyKey(p, 1f);
            p.Hip0.DepthRate = math.dot(p.StartVelocity, p.Into) * p.Duration;
            p.Hip4.DepthRate = p.ExitSpeed * p.Duration;
            return true;
        }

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
            return new SourceKey
            {
                T = t, Hips = math.lerp(a.Hips, b.Hips, u),
                PelvisRotation = math.slerp(a.PelvisRotation, b.PelvisRotation, Smooth(u)),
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

        private static float Warp(float t, float a, float b, float c, float x, float y, float z)
        {
            if (t <= a) return math.lerp(0f, x, math.saturate(t / a));
            if (t <= b) return math.lerp(x, y, math.saturate((t - a) / (b - a)));
            if (t <= c) return math.lerp(y, z, math.saturate((t - b) / (c - b)));
            return math.lerp(z, 1f, math.saturate((t - c) / (1f - c)));
        }
        private static float SourceTime(in UHPAMantlePlan p, float t, bool high)
            => Warp(t, p.Times.HandPlant, p.Times.LeadOn, p.Times.TrailOn,
                high ? HighHandPlant : HandPlant, high ? HighLeadOn : LeadOn, high ? HighTrailOn : TrailOn);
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
            return math.lerp(Key(index).T, HighKey(highIndex).T, Blend(p));
        }
        private static float PlanTime(in UHPAMantlePlan p, float t, bool high)
            => Warp(t, high ? HighHandPlant : HandPlant, high ? HighLeadOn : LeadOn, high ? HighTrailOn : TrailOn,
                p.Times.HandPlant, p.Times.LeadOn, p.Times.TrailOn);
        private static SourceKey Source(in UHPAMantlePlan p, float t)
            => Interpolate(LowSource(SourceTime(p, t, false)), HighSource(SourceTime(p, t, true)), Blend(p), t);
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
        private static SourceKey LimbSource(in UHPAMantlePlan p, float t, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff;
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float u = math.saturate((t - off) / (on - off));
            float lo = left ? TrailOff : 30f / 420f, hi = left ? TrailOn : LeadOn;
            float ho = left ? HighTrailOff : HighLeadOff, hn = left ? HighTrailOn : HighLeadOn;
            float lt = t <= off ? lo * math.saturate(t / off) : t < on ? math.lerp(lo, hi, u) : SourceTime(p, t, false);
            float ht = t <= off ? ho * math.saturate(t / off) : t < on ? math.lerp(ho, hn, u) : SourceTime(p, t, true);
            return Interpolate(LowSource(lt), HighSource(ht), Blend(p), t);
        }

        private static float3 FloorLaunch(in UHPAMantlePlan plan, bool left)
        {
            float3 high = left ? HighSource(HighTrailOff).LeftSole : HighSource(HighLeadOff).RightSole;
            if (left) { var trailPoint = math.lerp(Key(2).LeftSole, high, Blend(plan)); trailPoint.y = 0f; return trailPoint; }
            // Retiming source lead departure570 to both-hand plant600 carries the floor anchor by the
            // measured horizontal hip displacement, rather than stretching a leg back to its old anchor.
            float3 departureHip = new float3(-0.026790182f, 1.065349316f, -0.642841576f);
            float3 point = new float3(0.074065965f, 0.021770439f, -0.816730362f)+ Key(1).Hips - departureHip;
            point = math.lerp(point, high, Blend(plan));
            point.y = 0f;
            return point;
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

        public static float FreeFootContactBlend(in UHPAMantlePlan p, float t, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff, on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float u = math.saturate((t - off) / (on - off));
            float lowOff = left ? TrailOff : 30f / 420f, lowOn = left ? TrailOn : LeadOn;
            float lowRise = left ? Key(5).T : Key(2).T;
            float highOff = left ? HighTrailOff : HighLeadOff, highOn = left ? HighTrailOn : HighLeadOn;
            float highRise = left ? 239f / 464f : 179f / 464f; // measured I15 f915 trail lift / f855 lead near-top pose.
            float begin = math.lerp((lowRise - lowOff) / (lowOn - lowOff),
                (highRise - highOff) / (highOn - highOff), Blend(p));
            return Smooth((u - begin) / (.8f - begin));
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

        /// <summary>Preserve the measured free-leg flexion with this body's segment lengths even when
        /// depth snapping and interpolation shorten the world ankle path. Blend onto contact, retaining
        /// the recorded below-hip branch and the real floor; no collision candidates are evaluated.</summary>
        public static float3 ReferenceFreeAnkle(in UHPAMantlePlan p, float t, in UHPALimbData leg,
            bool left, float3 joint, float3 ankle, quaternion rotation, float footLength)
        {
            var source = LimbSource(p, t, left);
            float3 thigh = Vector(p, left ? source.LeftKnee : source.RightKnee);
            float3 reach = Vector(p, left ? source.LeftReach : source.RightReach);
            float3 reference = math.normalizesafe(thigh) * leg.UpperLength
                + math.normalizesafe(reach - thigh) * leg.LowerLength;
            float margin = ContactMargin * p.ReferenceLegLength;
            float near = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.y))) + margin;
            float far = math.sqrt(math.max(0f, leg.UpperLength * leg.UpperLength + leg.LowerLength * leg.LowerLength
                + 2f * leg.UpperLength * leg.LowerLength * math.cos(leg.FlexionLimitsRadians.x))) - margin;
            float radius = math.clamp(math.lerp(math.length(reference), math.distance(ankle, joint),
                FreeFootContactBlend(p, t, left)), near, far);
            float vertical = math.sqrt(math.max(0f, radius * radius - math.lengthsq((ankle - joint).xz)));
            ankle.y = joint.y + (reference.y <= 0f ? -vertical : vertical);
            quaternion sole = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float bottom = float.MaxValue;
            for (int i = 0; i < 4; i++)
                bottom = math.min(bottom, math.rotate(sole, FootClearance.SoleOffset(leg, footLength, i)).y);
            ankle.y = math.max(ankle.y, p.EdgePoint.y - p.Height - bottom);
            return ankle;
        }

        /// <summary>I7 measured toe-off, reused for both height references (retarget hypothesis).</summary>
        public static float ToeOffAngle(in UHPAMantlePlan p, float t, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff;
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            float start = left ? p.Times.HandPlant : .5f * p.Times.HandPlant;
            float u = math.saturate((t - off) / (on - off));
            float weight = t <= off ? Smooth((t - start) / (off - start)) : 1f - Smooth(u / .8f);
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

        private static float3 ShoulderInRoot(in UHPAMantlePlan p, in UHPABodyData body, in UHPALimbData arm,
            float3 hips, float t, float torsoHinge)
        {
            GlobalTorso(p, t, torsoHinge, out var pelvis, out var spine, out var chest);
            return hips + math.rotate(pelvis, body.SpineReference - body.HipsReference)
                + math.rotate(spine, body.ChestReference - body.SpineReference)
                + math.rotate(chest, arm.UpperReference - body.ChestReference);
        }

        /// <summary>The same measured torso chain used by the animation job, for contact diagnostics and arms.</summary>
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
            float rise = heightDifference > 0f ? Smooth((t - p.Times.TrailOff) / (p.Times.LeadOn - p.Times.TrailOff))
                : Smooth(t / p.Times.HandPlant);
            float3 hip = source.Hips * l;
            hip.y += heightDifference * rise + math.lerp(startCorrection, endCorrection, Smooth(t));
            float initialDepth = p.StartDepth + p.HipsForward;
            hip.z += (initialDepth - Source(p, 0f).Hips.z * l) * (1f - Smooth(t / p.Times.HandPlant));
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
            RetargetHands(ref pose, p, body, s);
            RetargetFreeFoot(ref pose, p, body, s, false);
            RetargetFreeFoot(ref pose, p, body, s, true);
            keys.Add(pose);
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
                    float swing = math.saturate((t - off) / (on - off));
                    // Once the reference arc crosses above the edge, keep that incoming target reachable
                    // too. Its height cannot be lowered through the solid top to satisfy a leg bound.
                    if (t <= off || t >= on || swing < .8f) continue;
                }
                var leg = left ? body.LeftLeg : body.RightLeg;
                float3 offset = math.rotate(worldPelvis, leg.UpperReference - body.HipsReference);
                float3 delta = foot.Position - hips - offset;
                float horizontal2 = math.lengthsq(delta.xz);
                float a = leg.UpperLength, b = leg.LowerLength;
                float near = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.y))) + margin;
                float far = math.sqrt(math.max(0f, a*a + b*b + 2f*a*b*math.cos(leg.FlexionLimitsRadians.x))) - margin;
                float centre = foot.Position.y - offset.y;
                float vertical = math.sqrt(math.max(0f, far*far - horizontal2));
                floor = math.max(floor, centre - vertical);
                ceiling = math.min(ceiling, centre + vertical);
                // The reference's planted hips are above their ankles. Keep that branch continuous,
                // including asymmetric upper/lower segments whose minimum folded span is substantial.
                if (horizontal2 < near*near)
                    floor = math.max(floor, centre + math.sqrt(near*near - horizontal2));
            }
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                if (t < p.Times.HandPlant || t > (left ? p.Times.LeftRelease : p.Times.RightRelease)) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = (left ? p.LeftPalm : p.RightPalm) + p.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 shoulder = math.rotate(p.Rotation, ShoulderInRoot(p, t, body, arm, float3.zero));
                float horizontal2 = math.lengthsq((hips + shoulder - wrist).xz);
                float reach = math.max(0f, CrawlBodySolver.MaximumArmDistance(arm) - margin);
                float near = math.sqrt(math.max(0f, arm.UpperLength * arm.UpperLength
                    + arm.LowerLength * arm.LowerLength + 2f * arm.UpperLength * arm.LowerLength
                    * math.cos(arm.FlexionLimitsRadians.y))) + margin;
                float vertical = math.sqrt(math.max(0f, reach*reach - horizontal2));
                floor = math.max(floor, wrist.y - shoulder.y - vertical);
                ceiling = math.min(ceiling, wrist.y - shoulder.y + vertical);
                // Recorded planted shoulders remain above their wrists. Prevent the captured edge
                // wrist from entering this body's minimum folded-arm sphere during the pull.
                if (horizontal2 < near * near)
                    floor = math.max(floor, wrist.y - shoulder.y + math.sqrt(near * near - horizontal2));
            }
            return floor <= ceiling ? math.clamp(hips.y, floor, ceiling) : hips.y;
        }

        private static void RetargetHands(ref UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s)
        {
            // A lower box needs a forward hinge, not a crouch that folds the hanging knee into its face.
            // A shoulder-reach hinge acts about the actual spine pivot. Preserve the measured pelvis
            // frame so adapting the shoulders does not add artificial hip flexion to world-space legs.
            float extra = 0f;
            float allowed = math.max(0f, p.PeakPitch - pose.Pitch);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
                if (pose.Time > release) continue;
                var arm = left ? body.LeftArm : body.RightArm;
                float3 wrist = Palm(p, pose.Time, left) + p.TopNormal * CrawlContact.PalmDepth(arm, body, s);
                float3 pivot = math.rotate(PelvisRotation(p, pose.Time), body.SpineReference - body.HipsReference);
                float3 d = math.rotate(math.inverse(p.Rotation), wrist - pose.Hips) - pivot;
                float3 shoulder = ShoulderInRoot(p, body, arm, float3.zero, pose.Time, pose.TorsoHinge) - pivot;
                float reach = math.max(0f, CrawlBodySolver.MaximumArmDistance(arm) - ContactMargin * p.ReferenceLegLength);
                if (math.length(d - shoulder) <= reach) continue;
                float aa = d.y * shoulder.y + d.z * shoulder.z;
                float bb = d.z * shoulder.y - d.y * shoulder.z;
                float kk = .5f * ((d.x - shoulder.x) * (d.x - shoulder.x) + d.y*d.y + d.z*d.z
                    + shoulder.y*shoulder.y + shoulder.z*shoulder.z - reach*reach);
                float radius = math.sqrt(aa*aa + bb*bb);
                if (radius < 1e-6f) continue;
                float angle = math.atan2(bb, aa) - math.acos(math.clamp(kk / radius, -1f, 1f));
                if (angle < 0f) angle += 2f * math.PI;
                extra = math.max(extra, math.min(angle, allowed) * Smooth(pose.Time / p.Times.HandPlant));
            }
            pose.Pitch += extra;
            pose.TorsoHinge = extra;
            float low = float.MinValue, high = float.MaxValue, strength = 0f;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                if ((left ? p.LeftPalmUsed : p.RightPalmUsed) == 0) continue;
                float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
                // Released hands follow their recorded path; they cannot keep pulling the pelvis onto
                // the planted ankle merely because a pose/animation blend still has nonzero weight.
                if (pose.Time > release) continue;
                float weight = Smooth(pose.Time / p.Times.HandPlant);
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
                float near = math.sqrt(math.max(0f, arm.UpperLength * arm.UpperLength
                    + arm.LowerLength * arm.LowerLength + 2f * arm.UpperLength * arm.LowerLength
                    * math.cos(arm.FlexionLimitsRadians.y))) + ContactMargin * p.ReferenceLegLength;
                float vertical = math.sqrt(math.max(0f, reach * reach - horizontal * horizontal));
                low = math.max(low, wrist.y - shoulder.y - vertical);
                high = math.min(high, wrist.y - shoulder.y + vertical);
                if (horizontal * horizontal < near * near)
                    low = math.max(low, wrist.y - shoulder.y + math.sqrt(near * near - horizontal * horizontal));
            }
            if (low <= high && high < float.MaxValue)
                pose.Hips.y = math.lerp(pose.Hips.y, math.clamp(pose.Hips.y, low, high), strength);
        }

        private static void RetargetFreeFoot(ref UHPAMantleReferencePose pose, in UHPAMantlePlan p,
            in UHPABodyData body, in UHPAGaitSettings s, bool left)
        {
            float off = left ? p.Times.TrailOff : p.Times.LeadOff, on = left ? p.Times.TrailOn : p.Times.LeadOn;
            if (pose.Time <= off || pose.Time >= on) return;
            float u = math.saturate((pose.Time - off) / (on - off));
            float sourceOff = left ? TrailOff : 30f / 420f;
            var source = LimbSource(p, pose.Time, left);
            var leg = left ? body.LeftLeg : body.RightLeg;
            float3 thigh = Vector(p, left ? source.LeftKnee : source.RightKnee);
            float3 reach = Vector(p, left ? source.LeftReach : source.RightReach);
            float3 joint = pose.Hips + math.rotate(math.mul(p.Rotation, PelvisRotation(p, pose.Time)),
                leg.UpperReference - body.HipsReference);
            float3 ankle = joint + math.normalizesafe(thigh) * leg.UpperLength
                + math.normalizesafe(reach - thigh) * leg.LowerLength;
            quaternion rotation = GaitMath.FootRotation(p.Rotation, leg, p.TopNormal, s);
            float3 sourceSole = ankle - SoleOffset(leg, rotation);
            float3 snapped = left ? pose.LeftSole : pose.RightSole;
            // Free flight preserves the recorded joint directions with the target body's real segment
            // lengths. The source arc then carries it to the snapped surface contact, with no search.
            float3 target = math.lerp(sourceSole, snapped, FreeFootContactBlend(p, pose.Time, left));
            target += p.Into * math.dot(snapped - target, p.Into);
            if (u < .8f)
            {
                float3 correctedAnkle = FreeAnkle(leg, joint, target + SoleOffset(leg, rotation),
                    ContactMargin * p.ReferenceLegLength);
                target.y += correctedAnkle.y - (target + SoleOffset(leg, rotation)).y;
            }
            if (u >= .8f - 1e-5f)
                target = snapped;
            if (left) pose.LeftSole = target; else pose.RightSole = target;
        }

        /// <summary>Transport the measured knee pole from recorded reach to retargeted reach. A thigh
        /// vector used directly as an IK hint can become parallel to the new reach and flip at that crossing.</summary>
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
            return ProportionedPole(p, leg, Vector(p, left ? key.LeftReach : key.RightReach),
                Vector(p, left ? key.LeftKnee : key.RightKnee), reach);
        }

        private static SourceKey ArmSource(in UHPAMantlePlan p, float t)
            => Interpolate(LowSource(SourceTime(p, t, false)), HighSource(SourceTime(p, t, true), true), Blend(p), t);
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
            var high = HighSource(SourceTime(p, t, true), true);
            return math.lerp(low, left ? high.LeftPalm : high.RightPalm, Blend(p));
        }

        /// <summary>Recorded wrist displacement anchored to the real palm surface, with source contacts locked.</summary>
        public static float3 Palm(in UHPAMantlePlan p, float t, bool left)
        {
            float3 plant = left ? p.LeftPalm : p.RightPalm;
            float release = left ? p.Times.LeftRelease : p.Times.RightRelease;
            if (t >= p.Times.HandPlant && t <= release) return plant;
            float anchor = t < p.Times.HandPlant ? p.Times.HandPlant : release;
            return plant + Vector(p, (SourcePalm(p, t, left) - SourcePalm(p, anchor, left)) * p.ReferenceLegLength);
        }

        private static float3 FootKey(in UHPAMantlePlan p, in UHPABodyData body, in UHPAGaitSettings s, in SourceKey source, float t, bool left)
        {
            float l = p.ReferenceLegLength;
            float off = left ? p.Times.TrailOff : p.Times.LeadOff;
            float on = left ? p.Times.TrailOn : p.Times.LeadOn;
            if (!left && t >= p.Times.LeadOn && t <= RecenterOff(p)) return p.ReferenceLeadPlant;
            if (left && t >= p.Times.TrailOn) return p.TrailLanding;
            if (!left && t >= RecenterOn(p)) return p.LeadLanding;
            if (!left && t > RecenterOff(p))
            {
                float u = math.saturate((t - RecenterOff(p)) / (RecenterOn(p) - RecenterOff(p)));
                return math.lerp(p.ReferenceLeadPlant, p.LeadLanding, Smooth(u))
                    + p.TopNormal * (FlatSoleClearance * l * math.sin(math.PI * u));
            }
            // Source foot lift precedes full hand plant; retime this swing to start after both palms.
            float originalOff = left ? TrailOff : 30f / 420f;
            float uSwing = math.saturate((t - off) / (on - off));
            float sourceTime = math.lerp(originalOff, on, uSwing);
            var sampled = LimbSource(p, t, left);
            float3 local = (left ? sampled.LeftSole : sampled.RightSole) * l;
            local.y *= p.Height / (MeasuredHeight(p) * l);
            var atOn = Source(p, on);
            float3 sourceOn = (left ? atOn.LeftSole : atOn.RightSole) * l;
            sourceOn.y = p.Height;
            float3 destination = left ? p.TrailLanding : p.ReferenceLeadPlant;
            float3 correction = destination - World(p, sourceOn);
            float3 sourceDeparture = left ? LimbSource(p, off, left).LeftSole : LimbSource(p, off, left).RightSole;
            float3 launchCorrection = (FloorLaunch(p, left) - sourceDeparture) * l;
            launchCorrection.y = 0f;
            float3 point = World(p, local) + correction * Smooth(uSwing)
                + Vector(p, launchCorrection) * (1f - Smooth(uSwing));
            // Complete-sole contact adds forward depth only after the reference is above the edge.
            // Keep the measured free depth through lift instead of advancing the ankle toward its final anchor.
            point -= p.Into * math.dot(correction, p.Into) * Smooth(uSwing);
            if (t <= off) point = World(p, FloorLaunch(p, left) * l);
            // Flattening a toe contact needs the heel over the edge before descent. This small added lift
            // is an explicit hypothesis, derived from the observed source heel being below its inferred top.
            point += p.TopNormal * (2f * FlatSoleClearance * l * math.sin(math.PI * uSwing));
            // Retarget the recorded toe-on-edge contact to a complete flat sole: the source's final
            // pre-contact sample is moved above the top while the entire footprint remains before the
            // face. The final cubic segment then crosses above the box and descends to its fixed contact.
            // The 80% crossing time is an explicit adaptation hypothesis, shared by both feet.
            var leg = left ? body.LeftLeg : body.RightLeg;
            quaternion rotation = GaitMath.FootRotation(p.Rotation, leg, p.TopNormal, s);
            quaternion soleRotation = math.mul(rotation, math.inverse(leg.EndRotationInRoot));
            float3 ankleOffset = SoleOffset(leg, rotation);
            float roll = t <= off ? math.radians(left ? 16.243f : 15.0784f) : ToeOffAngle(p, t, left);
            float toe = FootForwardExtent(p, leg, rotation, s.FootLengthHeightFraction * body.Height, roll);
            float crossing = .8f;
            if (uSwing <= crossing + 1e-5f)
            {
                float depth = math.dot(point - p.EdgePoint, p.Into);
                float wall = -toe - ContactMargin * l;
                if (depth > wall) point -= p.Into * (depth - wall);
            }
            if (uSwing >= crossing - 1e-5f)
            {
                float crossTime = math.lerp(off, on, crossing);
                var crossSource = LimbSource(p, crossTime, left);
                float3 crossSole = left ? crossSource.LeftSole : crossSource.RightSole;
                float crossExtent = FootForwardExtent(p, leg, rotation, s.FootLengthHeightFraction * body.Height, 0f);
                float crossDepth = crossSole.z * l + launchCorrection.z * (1f - Smooth(crossing));
                crossDepth = math.min(crossDepth, -crossExtent - ContactMargin * l);
                float destinationDepth = math.dot(destination - p.EdgePoint, p.Into);
                float depth = math.lerp(crossDepth, destinationDepth, Smooth((uSwing - crossing) / (1f - crossing)));
                point += p.Into * (depth - math.dot(point - p.EdgePoint, p.Into));
                float clearance = FlatSoleClearance * l * (1f - Smooth((uSwing - crossing) / (1f - crossing)));
                float height = math.dot(point - p.EdgePoint, p.TopNormal);
                if (height < clearance) point += p.TopNormal * (clearance - height);
            }
            if (t <= off)
            {
                return point;
            }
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
