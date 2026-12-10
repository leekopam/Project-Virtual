using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;

public class FacialMocapCameraRigTests
{
    [Test]
    public void Select_RaisesOnlyChosenCameraAndIgnoresUnknownIndex()
    {
        var root = new GameObject("CameraRigTest");
        try
        {
            var rig = root.AddComponent<FacialMocapCameraRig>();
            rig.cameras = new CinemachineCamera[3];
            for (int i = 0; i < rig.cameras.Length; i++)
            {
                var child = new GameObject($"Camera{i}");
                child.transform.SetParent(root.transform);
                rig.cameras[i] = child.AddComponent<CinemachineCamera>();
            }

            rig.Select(1);
            rig.Select(5);

            Assert.That(rig.CurrentIndex, Is.EqualTo(1));
            Assert.That((int)rig.cameras[0].Priority, Is.EqualTo(FacialMocapCameraRig.InactivePriority));
            Assert.That((int)rig.cameras[1].Priority, Is.EqualTo(FacialMocapCameraRig.ActivePriority));
            Assert.That((int)rig.cameras[2].Priority, Is.EqualTo(FacialMocapCameraRig.InactivePriority));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
