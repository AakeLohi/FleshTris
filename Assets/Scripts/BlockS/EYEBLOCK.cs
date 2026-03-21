
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Events;
// Attach this to a block prefab and add it to the BlockScript.behaviours array.
// It uses GridManager.onTick to test a small chance per tick.
// On explosion it destroys every block in the chosen column.
public class EYEBLOCK : MonoBehaviour, IBlockBehavior
{
    [Range(0f, 1f)]
    public float chancePerTick = 0.01f; // 2% per tick by default

    public float shutDuration = 1f;

    public bool hasShut = false;

    private GridManager gm;
    private BlockScript host;
    private UnityAction tickAction;

    public Sprite eyeOpen;

    public Sprite eyeShutting1;
    public Sprite eyeShutting2;

    public Sprite skin;


    public void OnPlaced(GridManager gm, BlockScript host)
    {
        this.gm = gm;
        this.host = host;
        tickAction = Tick;
        if (gm != null)
            gm.onTick.AddListener(tickAction);
    }

    public void OnRemoved(GridManager gm, BlockScript host)
    {
        if (gm != null && tickAction != null)
            gm.onTick.RemoveListener(tickAction);
        this.gm = null;
        this.host = null;
        tickAction = null;
    }

    void Tick()
    {
        Debug.Log("TICK");
        gm = GridManager.Instance;
        if (gm == null || host == null) return;

        if (Random.value >= chancePerTick || hasShut) return;

        StartCoroutine(ShutEye());
    }

    public IEnumerator ShutEye()
    {
        hasShut = true;
        float elapsed = 0f;

        while (elapsed < shutDuration)
        {
            float t = elapsed / shutDuration;


            if (t < 0.25f * shutDuration)
            {
                host.spriteRenderer.sprite = eyeOpen;
            }
            else if (t < 0.5f * shutDuration)
            {
                host.spriteRenderer.sprite = eyeShutting1;
            }
            else if (t < 0.75f * shutDuration)
            {
                host.spriteRenderer.sprite = eyeShutting2;
            }
            else if (t < 1f * shutDuration)
            {
                host.spriteRenderer.sprite = skin;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (host != null) host.type = BlockType.Skin;
    }

    void OnDestroy()
    {
        // ensure unsubscribed
        if (gm != null && tickAction != null)
            gm.onTick.RemoveListener(tickAction);
    }
}
