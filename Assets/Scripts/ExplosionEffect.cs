using UnityEngine;

/// Spawns an explosion effect (e.g. the Boom prefab) once at a position and removes it afterwards.
public static class ExplosionEffect
{
    public static void Spawn(GameObject prefab, Vector3 position, float scale, float lifetime)
    {
        if (prefab == null)
        {
            return;
        }

        GameObject effect = Object.Instantiate(prefab, position, Quaternion.identity);
        effect.transform.localScale *= scale;

        // The Boom prefab loops by default: play it just once.
        foreach (ParticleSystem particles in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            particles.Play(false);
        }

        Object.Destroy(effect, lifetime);
    }
}
