using Unity.Cinemachine;
using UnityEngine;

/// <summary>The gameplay Cinemachine camera: follows the player and locks in place for boss fights.</summary>
[RequireComponent(typeof(CinemachineCamera))]
public class TheCamera : MonoBehaviour
{
    CinemachineCamera cinemachineCamera;

    void Awake()
    {
        cinemachineCamera = GetComponent<CinemachineCamera>();
    }

    void OnEnable()
    {
        GameEvents.BossPhaseStarted += LockCamera;
    }

    void OnDisable()
    {
        GameEvents.BossPhaseStarted -= LockCamera;
    }

    public void Follow(Transform target)
    {
        cinemachineCamera.Follow = target;
        cinemachineCamera.LookAt = target;
    }

    public void LockCamera()
    {
        cinemachineCamera.Follow = null;
        cinemachineCamera.LookAt = null;
    }
}
