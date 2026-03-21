using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BlockType
{
    Empty,
    Eye,
    Nose,
    Mouth,
    Skin
}

public interface IBlockBehavior
{
    void OnPlaced(GridManager gm, BlockScript host);
    void OnRemoved(GridManager gm, BlockScript host);
}

[RequireComponent(typeof(SpriteRenderer))]
public class BlockScript : MonoBehaviour
{
    public BlockType type;
    public bool isActive = true;
    public SpriteRenderer spriteRenderer;
    public int mergeCount = 0;

    // components to enable/disable when placed/removed
    public MonoBehaviour[] behaviours;

    // optional particle to spawn when block is destroyed
    public ParticleSystem destructionParticle;

    // fade settings
    public float destructionDuration = 0.35f;

    bool isDestroying = false;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        // keep behaviours disabled until placement
        if (behaviours != null)
        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                var mb = behaviours[i];
                if (mb != null) mb.enabled = false;
            }
        }
    }

    // called when block is finalized in place
    public void OnPlaced(GridManager gm)
    {
        bool triggeredAny = false;

        if (behaviours != null)
        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                var mb = behaviours[i];
                if (mb == null) continue;

                mb.enabled = true;

                if (mb is IBlockBehavior ib)
                {
                    ib.OnPlaced(gm, this);
                    triggeredAny = true;
                }
            }
        }

        if (!triggeredAny)
        {
            var mbs = GetComponents<MonoBehaviour>();
            foreach (var mb in mbs)
            {
                if (mb == null) continue;
                if (mb is IBlockBehavior ib)
                {
                    if (!mb.enabled) mb.enabled = true;
                    ib.OnPlaced(gm, this);
                    triggeredAny = true;
                }
            }
        }
    }

    // notify attached behaviours about removal
    public void OnRemoved(GridManager gm)
    {
        if (behaviours != null)
        {
            for (int i = 0; i < behaviours.Length; i++)
            {
                var mb = behaviours[i];
                if (mb == null) continue;
                if (mb is IBlockBehavior ib) ib.OnRemoved(gm, this);
                mb.enabled = false;
            }
        }

        var mbs = GetComponents<MonoBehaviour>();
        foreach (var mb in mbs)
        {
            if (mb == null) continue;
            if (mb is IBlockBehavior ib) ib.OnRemoved(gm, this);
            mb.enabled = false;
        }
    }

    void OnDestroy()
    {
        OnRemoved(null);
    }

    // GridManager calls this to run the fade and then destroy the GameObject.
    public void PlayDestruction(GridManager gm)
    {
        if (isDestroying) return;
        isDestroying = true;

        // notify behaviours immediately
        OnRemoved(gm);

        // disable physics and interactions if present
        var col2 = GetComponent<Collider2D>();
        if (col2 != null) col2.enabled = false;
        var rb2 = GetComponent<Rigidbody2D>();
        if (rb2 != null) rb2.simulated = false;

        // spawn particle if set
        if (destructionParticle != null)
        {
            var ps = Instantiate(destructionParticle, transform.position, Quaternion.identity, transform.parent);
            ps.Play();
            Destroy(ps.gameObject, ps.main.duration + 0.25f);
        }

        // start fade coroutine
        StartCoroutine(FadeToBlackAndDestroy());
    }

    IEnumerator FadeToBlackAndDestroy()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, destructionDuration);

        // ensure we have a sprite renderer
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        Color startColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
        Color targetColor = new Color(0f, 0f, 0f, 0f); // black and fully transparent

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.Lerp(startColor, targetColor, t);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (spriteRenderer != null) spriteRenderer.color = targetColor;

        // final cleanup
        isActive = false;
        Destroy(gameObject);
    }
}
