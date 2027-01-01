using Amarcolina.NativeCurve;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;


// Make sure this script is used in a scene to avoid the NativeCurve being stripped from a build.
public class BuildUsage : MonoBehaviour
{
    [SerializeField] private AnimationCurve _curve;
    private UsageJob _job;
    private JobHandle _handle;
    private bool _isJobScheduled;


    void Start()
    {
        _job = new UsageJob()
        {
            Curve = new NativeCurve(_curve, Allocator.TempJob)
        };
        _handle = _job.Schedule();
        JobHandle.ScheduleBatchedJobs();

        _isJobScheduled = true;
    }

    private void Update()
    {
        if (!_isJobScheduled)
        {
            return;
        }

        _handle.Complete();
        _handle = default;

        Debug.Log($"Curve at 0.5: {_job.Curve.Evaluate(0.5f)}");
        _job.Curve.Dispose();
        _job = default;

        _isJobScheduled = false;
    }

    [BurstCompile(CompileSynchronously = true)]
    public struct UsageJob : IJob
    {
        public NativeCurve Curve;

        public void Execute()
        {
            Curve.Evaluate(0.5f);
        }
    }
}
