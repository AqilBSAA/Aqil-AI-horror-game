using UnityEngine;
using UnityEngine.Events;

public class HighlightGhost : MonoBehaviour
{
    [SerializeField]
    private Transform _player;

    [SerializeField]
    private float _maxDistance = 13;

    public UnityEvent OnSeeGhost;

    private bool _hasTriggered;

    private void OnEnable()
    {
        _hasTriggered = false;
    }

    private void Update()
    {
        if (_player == null || _hasTriggered)
        {
            return;
        }

        float distance = Vector3.Distance(_player.position, transform.position);

        if (distance <= _maxDistance)
        {
            _hasTriggered = true;
            OnSeeGhost?.Invoke();
        }
    }
}
