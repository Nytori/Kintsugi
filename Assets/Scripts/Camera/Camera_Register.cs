using UnityEngine;

public class Camera_Register : MonoBehaviour
{
    private void OnEnable()
    {
        Camera_Management.Register(GetComponent<Unity.Cinemachine.CinemachineCamera>());
    }

    private void OnDisable()
    {
        Camera_Management.Unregister(GetComponent<Unity.Cinemachine.CinemachineCamera>());
    }
}
