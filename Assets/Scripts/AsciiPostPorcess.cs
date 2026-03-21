using UnityEngine;

[ExecuteInEditMode]
public class AsciiPostProcess : MonoBehaviour
{
    public Material asciiMaterial;

    void OnRenderImage(RenderTexture src, RenderTexture dest)
    {
        if (asciiMaterial != null)
            Graphics.Blit(src, dest, asciiMaterial);
        else
            Graphics.Blit(src, dest);
    }
}
