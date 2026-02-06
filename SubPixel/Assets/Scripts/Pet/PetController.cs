using UnityEngine;

internal class PetController : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _spriteRenderer;

    private PetSettings _settings;
    private PetState _currentState;
    private Vector3 _targetPosition;
    private float _lingerTimer;
    private float _colorHue;

    private enum PetState
    {
        Idle,
        Walking,
        Lingering
    }

    private void OnValidate()
    {
        enabled = false;
    }

    internal void Initialize(PetSettings settings)
    {
        _settings = settings;
        _currentState = PetState.Idle;
        enabled = true;
    }

    private void Update()
    {
        switch (_currentState)
        {
            case PetState.Idle:
                PickRandomTarget();
                _currentState = PetState.Walking;
                break;

            case PetState.Walking:
                MoveTowardTarget();
                break;

            case PetState.Lingering:
                Linger();
                break;
        }
    }

    private void PickRandomTarget()
    {
        float halfSize = _settings.PetSizePixels / 2f;
        float x = Random.Range(halfSize, Screen.width - halfSize);
        float y = Random.Range(halfSize, Screen.height - halfSize);
        _targetPosition = new Vector3(x, y, 0f);
    }

    private void MoveTowardTarget()
    {
        float step = _settings.MoveSpeed * Time.deltaTime;
        transform.position = Vector3.MoveTowards(transform.position, _targetPosition, step);

        if (Vector3.Distance(transform.position, _targetPosition) < 0.5f)
        {
            _lingerTimer = _settings.LingerDuration;
            _currentState = PetState.Lingering;
        }
    }

    private void Linger()
    {
        _lingerTimer -= Time.deltaTime;
        _colorHue = (_colorHue + _settings.ColorCycleSpeed * Time.deltaTime) % 1f;
        _spriteRenderer.color = Color.HSVToRGB(_colorHue, 0.8f, 1f);

        if (_lingerTimer <= 0f)
        {
            _currentState = PetState.Idle;
        }
    }
}
