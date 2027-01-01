using Amarcolina.NativeCurve;
using UnityEngine;


// Make sure this script is used in a scene to avoid the NativeCurve being stripped from a build.
public class BuildUsage : MonoBehaviour
{
    [SerializeField] private AnimationCurve _curve;
    private NativeCurve _nativeCurve;


    void Awake()
    {
        _nativeCurve = new NativeCurve(_curve);
    }

    void OnDestroy()
    {
        _nativeCurve.Dispose();
        _nativeCurve = default;
    }
}
