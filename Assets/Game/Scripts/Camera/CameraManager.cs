using Unity.Cinemachine;
using UnityEngine;

public class CameraManager : MonoBehaviour
{
    [SerializeField]
    private CinemachinePanTilt _panTilt;

    [SerializeField]
    private CinemachineInputAxisController _cameraInput;

    public float PanAxis => _panTilt.PanAxis.Value;

    public void SetCameraInputEnabled(bool isActive)
    {
        _cameraInput.enabled = isActive;
    }

    public void ResetCameraRotation()
    {
        _panTilt.PanAxis.Value = 0;
        _panTilt.TiltAxis.Value = 0;
    }

    public void SetPanAxisValue(float panValue)
    {
        _panTilt.PanAxis.Value = panValue;
    }

    public void SetTiltAxisValue(float tiltValue)
    {
        _panTilt.TiltAxis.Value = tiltValue;
    }


    public Vector2 GetPanTiltValues()
    {
        return new Vector2(
            _panTilt.PanAxis.Value,
            _panTilt.TiltAxis.Value);
    }

    public bool PanAxisWraps => _panTilt.PanAxis.Wrap;

    public void SetPanTiltValues(float panValue, float tiltValue)
    {
        _panTilt.PanAxis.Value =
            _panTilt.PanAxis.ClampValue(panValue);

        _panTilt.TiltAxis.Value =
            _panTilt.TiltAxis.ClampValue(tiltValue);
    }

    public Vector2 GetPanTiltAnglesTowards(Vector3 worldPosition)
    {
        Camera mainCamera = Camera.main;

        Vector3 cameraPosition = mainCamera != null
            ? mainCamera.transform.position
            : _panTilt.transform.position;

        Vector3 direction = worldPosition - cameraPosition;

        Quaternion referenceRotation = GetPanTiltReferenceRotation();

        Vector3 localDirection =
            Quaternion.Inverse(referenceRotation) * direction;

        float horizontalDistance = Mathf.Sqrt(
            localDirection.x * localDirection.x +
            localDirection.z * localDirection.z);

        float pan = Mathf.Atan2(
            localDirection.x,
            localDirection.z) * Mathf.Rad2Deg;

        float tilt = -Mathf.Atan2(
            localDirection.y,
            horizontalDistance) * Mathf.Rad2Deg;

        return new Vector2(
            _panTilt.PanAxis.ClampValue(pan),
            _panTilt.TiltAxis.ClampValue(tilt));
    }

    private Quaternion GetPanTiltReferenceRotation()
    {
        switch (_panTilt.ReferenceFrame)
        {
            case CinemachinePanTilt.ReferenceFrames.ParentObject:
            {
                Transform parent = _panTilt.transform.parent;

                return parent != null
                    ? parent.rotation
                    : Quaternion.identity;
            }

            case CinemachinePanTilt.ReferenceFrames.TrackingTarget:
            {
                Transform trackingTarget = _panTilt.FollowTarget;

                return trackingTarget != null
                    ? trackingTarget.rotation
                    : Quaternion.identity;
            }

            case CinemachinePanTilt.ReferenceFrames.LookAtTarget:
            {
                Transform lookAtTarget = _panTilt.LookAtTarget;

                return lookAtTarget != null
                    ? lookAtTarget.rotation
                    : Quaternion.identity;
            }

            case CinemachinePanTilt.ReferenceFrames.World:
            default:
                return Quaternion.identity;
        }
    }
}

