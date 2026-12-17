using UnityEngine;

/// <summary>
/// Fizyczny rzucony kamyczek-wabik.
/// Po uderzeniu w podloge lub sciane robi glosny halas i wabi kota w to miejsce.
/// </summary>
public class ThrownPebble : MonoBehaviour
{
    public float distractionRadius = 35f;
    public float lifeTimeAfterHit = 8f;
    public AudioClip hitClip;

    private bool hasTriggeredNoise = false;
    private Transform playerTransform;

    public void Initialize(Transform player, AudioClip impactClip)
    {
        playerTransform = player;
        hitClip = impactClip;
        Destroy(gameObject, 15f);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision != null && collision.collider != null && playerTransform != null)
        {
            if (collision.collider.transform == playerTransform || collision.collider.transform.IsChildOf(playerTransform))
                return;
        }

        if (hasTriggeredNoise) return;
        hasTriggeredNoise = true;

        Vector3 hitPos = (collision != null && collision.contactCount > 0)
            ? collision.GetContact(0).point
            : transform.position;

        PlayImpactSound(hitPos);
        AlertCatsToPosition(hitPos);
        Destroy(gameObject, lifeTimeAfterHit);
    }

    private void PlayImpactSound(Vector3 pos)
    {
        if (hitClip == null)
        {
#if UNITY_EDITOR
            hitClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/impactPlate_heavy_000.ogg");
#endif
        }
        if (hitClip != null)
        {
            AudioSource.PlayClipAtPoint(hitClip, pos, 0.9f);
        }
    }

    private void AlertCatsToPosition(Vector3 hitPos)
    {
        EnemyStalker[] cats = FindObjectsByType<EnemyStalker>(FindObjectsSortMode.None);
        for (int i = 0; i < cats.Length; i++)
        {
            if (cats[i] == null) continue;
            float dist = Vector3.Distance(cats[i].transform.position, hitPos);
            if (dist <= distractionRadius)
            {
                cats[i].HearDecoyNoise(hitPos, distractionRadius);
            }
        }
    }
}
