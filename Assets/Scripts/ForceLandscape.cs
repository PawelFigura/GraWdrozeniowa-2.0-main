
using UnityEngine;

public class ForceLandscape : MonoBehaviour
{
    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;

        Debug.Log("Orientation: " + Screen.orientation);
        Debug.Log("Resolution: " + Screen.width + " x " + Screen.height);
    }
}
