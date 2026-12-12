#if LAST_SOLDIER_RUSTORE
using UnityEngine;
using UnityEngine.UI;

public sealed class WinterBackdrop : MonoBehaviour
{
    Material frost;
    Image image;
    float nextUpdate;
    void OnEnable()
    {
        image = GetComponent<Image>();
        if (frost == null) frost = new Material(Resources.Load<Shader>("WinterGround"));
        nextUpdate = 0;
        Update();
    }

    void Update()
    {
        if (Time.unscaledTime < nextUpdate) return;
        nextUpdate = Time.unscaledTime + .5f;
        image.material = WinterFestival.Winter ? frost : null;
    }

    void OnDestroy() { if (frost != null) Destroy(frost); }
}
#endif
