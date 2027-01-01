using System;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using Random = UnityEngine.Random;


namespace Amarcolina.NativeCurve.Tests
{
    public class NativeCurveTests
    {
        private const float TOLERANCE = 0.0001f;

        private AnimationCurve _curveRef;
        private NativeCurve _curveNat;
        private NativeArray<float> _floatArray;

        [TearDown]
        public void TearDown()
        {
            if(_curveNat.IsCreated)
            {
                _curveNat.Dispose();
            }

            if(_floatArray.IsCreated)
            {
                _floatArray.Dispose();
            }
        }

        [Test]
        public void TestBasicCurveIsEqual(
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode preMode,
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode postMode
        )
        {
            _curveRef = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
            _curveRef.preWrapMode = preMode;
            _curveRef.postWrapMode = postMode;

            _curveNat = new NativeCurve(_curveRef);

            AssertCurvesEqual();
        }

        [Test]
        public void TestInfiniteTangentCurvesAreEqual(
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode preMode,
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode postMode
        )
        {
            _curveRef = new AnimationCurve(
                new Keyframe(0, 0),
                new Keyframe(0.5f, 0.2f),
                new Keyframe(0.5f, 0.8f),
                new Keyframe(1, 1));

            _curveRef.preWrapMode = preMode;
            _curveRef.postWrapMode = postMode;

            _curveNat = new NativeCurve(_curveRef);

            AssertCurvesEqual();
        }

        [Test]
        public void TestMultiStackedKeyframesAreEqual(
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode preMode,
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode postMode
        )
        {
            _curveRef = new AnimationCurve(
                new Keyframe(0, 0),
                new Keyframe(0.5f, 0.2f),
                new Keyframe(0.5f, 0.4f),
                new Keyframe(0.5f, 0.6f),
                new Keyframe(0.5f, 0.8f),
                new Keyframe(1, 1));

            _curveRef.preWrapMode = preMode;
            _curveRef.postWrapMode = postMode;

            _curveNat = new NativeCurve(_curveRef);

            AssertCurvesEqual();
        }

        [Test]
        [Repeat(10)]
        public void TestMultiCurveIsEqual(
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode preMode,
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode postMode
        )
        {
            Keyframe[] keyframes = new Keyframe[10];
            for(int i = 0; i < keyframes.Length; i++)
            {
                keyframes[i] = new Keyframe(i / 10.0f, Random.value);
            }

            _curveRef = new AnimationCurve(keyframes);
            _curveRef.preWrapMode = preMode;
            _curveRef.postWrapMode = postMode;

            _curveNat = new NativeCurve(_curveRef);

            AssertCurvesEqual();
        }

        [Test]
        [Repeat(10)]
        public void TestUnlinkedTangentCurvesAreEqual(
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode preMode,
            [Values(WrapMode.Clamp, WrapMode.Loop, WrapMode.PingPong)]
            WrapMode postMode
        )
        {
            Keyframe[] keyframes = new Keyframe[10];
            for(int i = 0; i < keyframes.Length; i++)
            {
                keyframes[i] = new Keyframe(i, Random.value, Random.Range(-10, 10), Random.Range(-10, 10));
            }

            _curveRef = new AnimationCurve(keyframes);
            _curveRef.preWrapMode = preMode;
            _curveRef.postWrapMode = postMode;

            _curveNat = new NativeCurve(_curveRef);

            AssertCurvesEqual();
        }

        [Test]
        public void TestCanDeallocateOnJobCompletion([Values(Allocator.Persistent, Allocator.TempJob)] Allocator allocator)
        {
            _curveRef = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
            NativeCurve toTest = new NativeCurve(_curveRef, allocator);

            JobHandle job = new JobThatDeallocates()
            {
                Curve = toTest
            }.Schedule();

            job.Complete();

            //We expect that trying to dispose again throws an exception
            Assert.That(() => toTest.Dispose(), Throws.InstanceOf<ObjectDisposedException>());
        }

        [Test]
        public void TestCanReadFromMultipleJobThreads()
        {
            _curveRef = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
            _floatArray = new NativeArray<float>(512, Allocator.TempJob);

            new JobThatReadsOnMultiple()
                {
                    Curve = _curveRef.ToNative(),
                    Results = _floatArray
                }.Schedule(_floatArray.Length, 8)
                .Complete();

            for(int i = 0; i < _floatArray.Length; i++)
            {
                Assert.That(_floatArray[i], Is.EqualTo(_curveRef.Evaluate(i / (float)_floatArray.Length)).Within(TOLERANCE));
            }
        }

        [Test]
        public void TestDisposingWhileJobIsScheduledThrowsException()
        {
            InconclusiveIfNoSafety();
            InconclusiveIfNoJobDebugger();

            _curveRef = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
            _curveNat = new NativeCurve(_curveRef);

            JobHandle handle = new EmptyCurveJob() { Curve = _curveNat }.Schedule();
            try
            {
                Assert.That(() => { _curveNat.Dispose(); }, Throws.InvalidOperationException);
            }
            finally
            {
                handle.Complete();
            }

            //The failed Dispose must not have modified the curve
            Assert.That(_curveNat.Count, Is.EqualTo(2));
            AssertCurvesEqual();
        }

        [Test]
        public void TestUsingCopyAfterDisposingThrowsException()
        {
            InconclusiveIfNoSafety();

            _curveRef = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));
            _curveNat = new NativeCurve(_curveRef);

            var curveCopy = _curveNat;
            _curveNat.Dispose();

            //Evaluate is checked first because it only reads, Dispose would free the memory twice if the safety check is missing
            Assert.That(() => { curveCopy.Evaluate(0.5f); }, Throws.InstanceOf<ObjectDisposedException>());
            Assert.That(() => { curveCopy.Dispose(); }, Throws.InstanceOf<ObjectDisposedException>());
        }

        [Test]
        public void TestEvaluatingAfterDisposingThrowsException()
        {
            InconclusiveIfNoSafety();

            _curveNat = new NativeCurve(new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1)));
            _curveNat.Dispose();

            Assert.That(() => { _curveNat.Evaluate(0.5f); }, Throws.InstanceOf<ObjectDisposedException>());
        }

        //Does not access the curve, so that a missing safety check fails the test instead of using freed memory
        private struct EmptyCurveJob : IJob
        {
            public NativeCurve Curve;

            public void Execute() { }
        }

        private struct JobThatDeallocates : IJob
        {
            [DeallocateOnJobCompletion] public NativeCurve Curve;

            public void Execute() { }
        }

        private struct JobThatReadsOnMultiple : IJobParallelFor
        {
            [DeallocateOnJobCompletion] public NativeCurve Curve;
            public NativeArray<float> Results;

            public void Execute(int index)
            {
                Results[index] = Curve.Evaluate(index / (float)Results.Length);
            }
        }

        private void InconclusiveIfNoSafety()
        {
            bool isOn = false;
            CheckSafetyChecks(ref isOn);
            if(!isOn)
            {
                Assert.Inconclusive("This test requires safety checks");
            }
        }

        private void InconclusiveIfNoJobDebugger()
        {
            if(!JobsUtility.JobDebuggerEnabled)
            {
                Assert.Inconclusive("This test requires the jobs debugger");
            }
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private void CheckSafetyChecks(ref bool isOn)
        {
            isOn = true;
        }

        private void AssertCurvesEqual()
        {
            //Test for equality at each key
            for(int i = 0; i < _curveRef.length; i++)
            {
                float t0 = _curveRef[i].time;
                float t1 = t0 - 0.001f;
                float t2 = t0 + 0.001f;

                //Results should always be exact when sampling at the exact time as a keyframe
                AssertExactAt(t0);

                //Test the results on either side of each keyframe as well
                AssertAproxAt(t1);
                AssertAproxAt(t2);
            }

            //Test 100 different regions accross the curve
            for(int i = 0; i < 100; i++)
            {
                float t = Mathf.Lerp(_curveRef[0].time, _curveRef[_curveRef.length - 1].time, i / 100.0f);
                AssertAproxAt(t);
            }

            //Test 100 different regions ranging from 0-100 durations away from the defined curve
            float duration = _curveRef[_curveRef.length - 1].time - _curveRef[0].time;
            for(int i = 0; i < 100; i++)
            {
                float factor = i / 100.0f + i;
                float t0 = _curveRef[0].time - factor * duration;
                float t1 = _curveRef[_curveRef.length - 1].time + factor * duration;

                AssertAproxAt(t0);
                AssertAproxAt(t1);
            }
        }

        private void AssertExactAt(float t)
        {
            float expected = _curveRef.Evaluate(t);
            float actual = _curveNat.Evaluate(t);
            Assert.That(actual, Is.EqualTo(expected), $"Expected value {expected} at time {t} but got {actual}.");
        }

        private void AssertAproxAt(float t)
        {
            float expected = _curveRef.Evaluate(t);
            float actual = _curveNat.Evaluate(t);
            Assert.That(actual, Is.EqualTo(expected).Within(TOLERANCE), $"Expected value {expected} at time {t} but got {actual}.");
        }
    }
}