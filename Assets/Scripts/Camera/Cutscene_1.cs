using UnityEngine;

public class Cutscene_1 : MonoBehaviour
{
    public Unity.Cinemachine.CinemachineCamera cam1;
    public Unity.Cinemachine.CinemachineCamera cam2;

    public float timer = 5f;
    public float walkSpeed = 5f;

    public GameObject Man;
    public GameObject Arrive;

    void Update()
    {
        Camera_Management.SwitchCamera(cam1);

        timer -= Time.deltaTime;

        if (timer > 0)
        {
            Man.transform.position = Vector3.MoveTowards(Man.transform.position, Arrive.transform.position, walkSpeed * Time.deltaTime);
        }

        if (timer < 0)
        {
            Camera_Management.SwitchCamera(cam2);
        }
    }
}
