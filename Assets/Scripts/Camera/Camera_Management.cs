using UnityEngine;
using System.Collections.Generic;

public class Camera_Management : MonoBehaviour
{
    static List<Unity.Cinemachine.CinemachineCamera> cameras = new List<Unity.Cinemachine.CinemachineCamera>();

    public static Unity.Cinemachine.CinemachineCamera ActiveCamera = null;

    public static bool IsActiveCamera(Unity.Cinemachine.CinemachineCamera camera)
    {
        return camera == ActiveCamera;
    }

    public static void SwitchCamera(Unity.Cinemachine.CinemachineCamera newCamera)
    {
        newCamera.Priority = 2;
        ActiveCamera = newCamera;

        foreach (Unity.Cinemachine.CinemachineCamera cam in cameras) 
        {
            if (cam != newCamera)
            {
                cam.Priority = 1;
            }
        }
    }

    public static void Register(Unity.Cinemachine.CinemachineCamera camera)
    {
        cameras.Add(camera);
    }

    public static void Unregister(Unity.Cinemachine.CinemachineCamera camera)
    {
        cameras.Remove(camera);
    }
}
