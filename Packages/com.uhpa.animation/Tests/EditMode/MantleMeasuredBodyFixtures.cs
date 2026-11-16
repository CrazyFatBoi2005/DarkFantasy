using NUnit.Framework;
using UHPA.Baked;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    internal static class MantleMeasuredBodyFixtures
    {
        // Exact public immutable body packet exported from actual Zombie before animation, film043752.
        // Test-only boxing preserves every saved bind/reference field, including asymmetric leg lengths.
        private static T ExactBodyValue<T>(object[] pairs) where T:struct
        {
            object value=default(T);
            for(int i=0;i<pairs.Length;i+=2)
            {
                var field=typeof(T).GetField((string)pairs[i]);
                Assert.That(field,Is.Not.Null);
                field.SetValue(value,pairs[i+1]);
            }
            return (T)value;
        }

        internal static UHPABodyData ExactZombieBody043752()=>ExactBodyValue<UHPABodyData>(new object[]{
                    "CrawlLeftShoulderOffset",new float3(-0.139774323f,0.05958671f,0.533604741f),
                    "CrawlRightShoulderOffset",new float3(0.149549484f,0.0595867336f,0.528717339f),
                    "Height",1.06488729f,
                    "MinimumLegReach",0.463282049f,
                    "HipsReference",new float3(0.00389289856f,-0.4073004f,-0.112539291f),
                    "HeadReference",new float3(-0.0009937286f,0.194050848f,-0.09298897f),
                    "NeckReference",new float3(-0.0009937286f,0.09382552f,-0.12720108f),
                    "LeftClavicleReference",new float3(-0.0487613678f,0.14260906f,-0.08565712f),
                    "RightClavicleReference",new float3(0.053440094f,0.140236318f,-0.0848045349f),
                    "LeftClaviclePresent",(byte)1,
                    "RightClaviclePresent",(byte)1,
                    "SpineReference",new float3(-0.0009937286f,-0.238618016f,-0.112539291f),
                    "ChestReference",new float3(-0.0009937286f,-0.06594914f,-0.112539291f),
                    "RootScaleAtBind",new float3(1.0f,1.0f,1.0f),
                    "HipsRotationInRoot",new quaternion(0.0f,-4.42378223e-08f,0.0144824237f,0.9998951f),
                    "SpineRotationInRoot",new quaternion(-5.96046448e-08f,6.57305543e-10f,-4.61105e-09f,0.99999994f),
                    "HeadRotationInRoot",new quaternion(0.0620963871f,2.27009878e-08f,-0.00330510363f,0.9980648f),
                    "LeftArmClearance",default(UHPArmClearanceData),
                    "RightArmClearance",default(UHPArmClearanceData),
                    "LeftLeg",ExactBodyValue<UHPALimbData>(new object[]{
                        "UpperRole",13,
                        "MiddleRole",14,
                        "EndRole",15,
                        "UpperLength",0.324180573f,
                        "LowerLength",0.139101475f,
                        "Reach",0.463282049f,
                        "MiddleContactDepth",0.04071569f,
                        "UpperReference",new float3(-0.14812088f,-0.404334724f,-0.09418106f),
                        "MiddleReference",new float3(-0.168329239f,-0.7276227f,-0.10720253f),
                        "EndReference",new float3(-0.182987213f,-0.865949f,-0.107652664f),
                        "ContactReference",new float3(-0.182987213f,-0.926414669f,-0.107652664f),
                        "SupportOffsetMetres",new float3(0.000280654029f,0.00399077358f,0.0603331476f),
                        "UpperAxisLocal",new float3(2.52810946e-06f,1.0f,-3.016494e-08f),
                        "LowerAxisLocal",new float3(9.0520125e-06f,1.0f,4.027208e-06f),
                        "BendDirectionInRoot",new float3(-0.00219078548f,-0.0290043652f,0.9995769f),
                        "UpperRotationInRoot",new quaternion(0.9945093f,-0.0290733315f,-0.0978495553f,-0.0230548382f),
                        "MiddleRotationInRoot",new quaternion(0.998211f,-0.0526996925f,-0.0280694067f,-0.003100574f),
                        "EndRotationInRoot",new quaternion(0.7292761f,-0.0350090079f,0.0340091735f,0.6824766f),
                        "EndRotationRelativeToMiddle",new quaternion(-0.680741847f,0.09049354f,0.0155650154f,0.7267457f),
                        "FlexionLimitsRadians",new float2(0.0f,2.70526028f),
                        "PalmNormalLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmThumbAxisLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmInnerAxisLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmContactDepth",0.0f,
                        "KneelingAnkleHeight",0.0874327049f,
                        "SolePointsPresent",(byte)1,
                        "SoleHeelOffsetInRoot",new float3(0.0418740436f,-0.0604655072f,-0.099324666f),
                        "SoleToeOffsetInRoot",new float3(-0.0102039343f,-0.06046547f,0.185354292f),
                        "SoleInnerOffsetInRoot",new float3(0.102196619f,-0.0604655f,0.185354263f),
                        "SoleOuterOffsetInRoot",new float3(-0.125066638f,-0.0604655f,0.185354263f)
                    }),
                    "RightLeg",ExactBodyValue<UHPALimbData>(new object[]{
                        "UpperRole",17,
                        "MiddleRole",18,
                        "EndRole",19,
                        "UpperLength",0.323540032f,
                        "LowerLength",0.141514555f,
                        "Reach",0.465054572f,
                        "MiddleContactDepth",0.0471416339f,
                        "UpperReference",new float3(0.158409119f,-0.406875432f,-0.0953369141f),
                        "MiddleReference",new float3(0.166326523f,-0.730084658f,-0.1076355f),
                        "EndReference",new float3(0.180999756f,-0.870836437f,-0.107652664f),
                        "ContactReference",new float3(0.180999756f,-0.9257855f,-0.107652664f),
                        "SupportOffsetMetres",new float3(-0.0008325782f,0.00225793757f,0.0548963845f),
                        "UpperAxisLocal",new float3(2.26649013e-06f,1.0f,1.09384509e-07f),
                        "LowerAxisLocal",new float3(2.665349e-06f,1.0f,-1.447844e-07f),
                        "BendDirectionInRoot",new float3(0.00128899561f,-0.02647305f,0.999648333f),
                        "UpperRotationInRoot",new quaternion(0.9948806f,0.0103050768f,0.09849441f,-0.0201244652f),
                        "MiddleRotationInRoot",new quaternion(0.9982594f,0.05189013f,0.0279849917f,-0.0015155673f),
                        "EndRotationInRoot",new quaternion(0.718609f,0.0722539f,-0.0643964857f,0.6886463f),
                        "EndRotationRelativeToMiddle",new quaternion(-0.683173239f,-0.120238118f,-0.0540135838f,0.7182616f),
                        "FlexionLimitsRadians",new float2(0.0f,2.70526028f),
                        "PalmNormalLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmThumbAxisLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmInnerAxisLocal",new float3(0.0f,0.0f,0.0f),
                        "PalmContactDepth",0.0f,
                        "KneelingAnkleHeight",0.0714385957f,
                        "SolePointsPresent",(byte)1,
                        "SoleHeelOffsetInRoot",new float3(-0.00344527652f,-0.05494918f,-0.08167598f),
                        "SoleToeOffsetInRoot",new float3(0.0216518827f,-0.0549491644f,0.177384168f),
                        "SoleInnerOffsetInRoot",new float3(-0.07237278f,-0.0549491644f,0.177384138f),
                        "SoleOuterOffsetInRoot",new float3(0.136111587f,-0.0549491942f,0.177384183f)
                    }),
                    "LeftArm",ExactBodyValue<UHPALimbData>(new object[]{
                        "UpperRole",6,
                        "MiddleRole",7,
                        "EndRole",8,
                        "UpperLength",0.2702045f,
                        "LowerLength",0.230740517f,
                        "Reach",0.500945032f,
                        "MiddleContactDepth",0.012523626f,
                        "UpperReference",new float3(-0.135881424f,0.136686027f,-0.09298897f),
                        "MiddleReference",new float3(-0.3391075f,-0.041372f,-0.0952205658f),
                        "EndReference",new float3(-0.476837158f,-0.225160778f,-0.07300758f),
                        "ContactReference",new float3(-0.476837158f,-0.241134226f,-0.07300758f),
                        "SupportOffsetMetres",new float3(0.009057627f,0.01021457f,-0.008292699f),
                        "UpperAxisLocal",new float3(3.68110955e-06f,1.0f,5.56991836e-06f),
                        "LowerAxisLocal",new float3(-2.31679769e-06f,1.0f,-2.79307324e-06f),
                        "BendDirectionInRoot",new float3(-0.6620716f,0.5989723f,-0.450437546f),
                        "UpperRotationInRoot",new quaternion(0.831783533f,-0.375254571f,-0.37097764f,-0.1723252f),
                        "MiddleRotationInRoot",new quaternion(0.885665357f,-0.312347949f,-0.337425351f,-0.06465402f),
                        "EndRotationInRoot",new quaternion(0.8207044f,-0.40493f,-0.382338881f,-0.12764582f),
                        "EndRotationRelativeToMiddle",new quaternion(0.0772005245f,-0.07538739f,0.0839359462f,0.990612149f),
                        "FlexionLimitsRadians",new float2(0.0f,2.70526028f),
                        "PalmNormalLocal",new float3(0.73412466f,-0.225470483f,-0.640487254f),
                        "PalmThumbAxisLocal",new float3(-0.66116786f,-0.0225244462f,-0.7498988f),
                        "PalmInnerAxisLocal",new float3(0.379697919f,-0.7622629f,-0.524198651f),
                        "PalmContactDepth",0.0508661643f,
                        "KneelingAnkleHeight",0.0f,
                        "SolePointsPresent",(byte)0,
                        "SoleHeelOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleToeOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleInnerOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleOuterOffsetInRoot",new float3(0.0f,0.0f,0.0f)
                    }),
                    "RightArm",ExactBodyValue<UHPALimbData>(new object[]{
                        "UpperRole",10,
                        "MiddleRole",11,
                        "EndRole",12,
                        "UpperLength",0.23690179f,
                        "LowerLength",0.2580017f,
                        "Reach",0.494903475f,
                        "MiddleContactDepth",0.0123725869f,
                        "UpperReference",new float3(0.153442383f,0.131798685f,-0.09298897f),
                        "MiddleReference",new float3(0.3396759f,-0.0146216154f,-0.09378052f),
                        "EndReference",new float3(0.499641418f,-0.215814292f,-0.07147789f),
                        "ContactReference",new float3(0.499641418f,-0.231787562f,-0.07147789f),
                        "SupportOffsetMetres",new float3(-0.007876618f,0.01197969f,-0.00704221241f),
                        "UpperAxisLocal",new float3(-3.36515882e-06f,1.0f,2.39020619e-06f),
                        "LowerAxisLocal",new float3(3.22712e-06f,1.0f,-1.15512125e-06f),
                        "BendDirectionInRoot",new float3(0.671872437f,0.6468074f,-0.360872f),
                        "UpperRotationInRoot",new quaternion(0.820804f,0.398021668f,0.367848665f,-0.180408865f),
                        "MiddleRotationInRoot",new quaternion(0.8819325f,0.323491454f,0.334816277f,-0.07380369f),
                        "EndRotationInRoot",new quaternion(0.848896146f,0.338184834f,0.392894745f,-0.103152514f),
                        "EndRotationRelativeToMiddle",new quaternion(0.0144535778f,0.07069206f,-0.0181054883f,0.9972296f),
                        "FlexionLimitsRadians",new float2(0.0f,2.70526028f),
                        "PalmNormalLocal",new float3(-0.7452672f,-0.04631424f,-0.6651553f),
                        "PalmThumbAxisLocal",new float3(0.665895f,-0.000734612346f,-0.7460444f),
                        "PalmInnerAxisLocal",new float3(-0.4625299f,-0.6552233f,-0.597283959f),
                        "PalmContactDepth",0.0508661643f,
                        "KneelingAnkleHeight",0.0f,
                        "SolePointsPresent",(byte)0,
                        "SoleHeelOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleToeOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleInnerOffsetInRoot",new float3(0.0f,0.0f,0.0f),
                        "SoleOuterOffsetInRoot",new float3(0.0f,0.0f,0.0f)
                    })
        });
    }
}
