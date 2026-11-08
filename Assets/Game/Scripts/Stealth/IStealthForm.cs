using UnityEngine;
namespace DarkFantasy.Stealth
{
    public interface IStealthForm
    {
        bool FormActive {get;}
        int StealthBonus {get;}
        Vector3 StealthSample(int index);
    }
}
