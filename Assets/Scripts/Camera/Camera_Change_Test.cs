using UnityEngine;

public class Camera_Change_Test : MonoBehaviour
{
    public Unity.Cinemachine.CinemachineCamera cam1;
    public Unity.Cinemachine.CinemachineCamera cam2;

    public float timer = 5f;
    public float pullSpeed = 5f;

    public GameObject Map;
    public GameObject Pull_Up;
    public GameObject Pull_Down;

    void Update()
    {
        Camera_Management.SwitchCamera(cam1);

        timer -= Time.deltaTime;

        if (timer > 0)
        {
            Map.transform.position = Vector3.MoveTowards(Map.transform.position, Pull_Up.transform.position, pullSpeed * Time.deltaTime);
        }

        if( timer < 0 )
        {
            Camera_Management.SwitchCamera(cam2);
        }

        if(timer < -1.5 )
        {
            Map.transform.position = Vector3.MoveTowards(Map.transform.position, Pull_Down.transform.position, pullSpeed * Time.deltaTime);
        }
    }
}
