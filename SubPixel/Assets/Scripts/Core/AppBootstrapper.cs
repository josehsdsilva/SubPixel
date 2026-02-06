using UnityEngine;

internal class AppBootstrapper : MonoBehaviour
{
    [SerializeField] private TransparentWindowController _transparentWindowController;
    [SerializeField] private PetController _petController;
    [SerializeField] private PetSettings _petSettings;

    private void Start()
    {
        // Performance: low framerate, no vsync
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = _petSettings.TargetFrameRate;

        // Set up camera for 1:1 pixel mapping (1 world unit = 1 screen pixel)
        Camera mainCamera = Camera.main;
        mainCamera.orthographicSize = Screen.height / 2f;
        mainCamera.transform.position = new Vector3(Screen.width / 2f, Screen.height / 2f, -10f);
        mainCamera.clearFlags = CameraClearFlags.SolidColor;
        mainCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);

        // Make window transparent and topmost (no-op in Editor)
        _transparentWindowController.Initialize();

        // Start pet behavior
        _petController.Initialize(_petSettings);
    }
}
