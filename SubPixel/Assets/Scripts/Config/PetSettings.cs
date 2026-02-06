using UnityEngine;

[CreateAssetMenu(fileName = "PetSettings", menuName = "SubPixel/Pet Settings")]
internal class PetSettings : ScriptableObject
{
    [Header("Movement")]
    [SerializeField] private float _moveSpeed = 100f;
    [SerializeField] private float _lingerDuration = 10f;
    [SerializeField] private float _fleeSpeed = 300f;

    [Header("Exclusion")]
    [SerializeField] private float _mouseExclusionRadius = 150f;
    [SerializeField] private float _windowPollInterval = 0.5f;

    [Header("Visuals")]
    [SerializeField] private float _colorCycleSpeed = 1f;
    [SerializeField] private int _petSizePixels = 64;

    [Header("Performance")]
    [SerializeField] private int _targetFrameRate = 30;

    internal float MoveSpeed => _moveSpeed;
    internal float LingerDuration => _lingerDuration;
    internal float FleeSpeed => _fleeSpeed;
    internal float MouseExclusionRadius => _mouseExclusionRadius;
    internal float WindowPollInterval => _windowPollInterval;
    internal float ColorCycleSpeed => _colorCycleSpeed;
    internal int PetSizePixels => _petSizePixels;
    internal int TargetFrameRate => _targetFrameRate;
}
