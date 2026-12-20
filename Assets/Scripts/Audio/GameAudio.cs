using UnityEngine;

public static class GameAudio
{
    private static AudioManager AM => AudioManager.Instance;

    public static AudioSource PlaySFX(AudioClip clip, float volume = 1f, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        return AM.PlaySFX(clip, volume, pitch, category);
    }

    public static AudioSource Play3D(AudioClip clip, Vector3 position, float volume = 1f, float minDistance = 2f, float maxDistance = 45f, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        return AM.Play3D(clip, position, volume, minDistance, maxDistance, pitch, category);
    }

    public static void StartLoop(string loopKey, AudioClip clip, float volume = 1f, Vector3? position = null, float pitch = 1f, AudioCategory category = AudioCategory.SFX)
    {
        AM.StartLoop(loopKey, clip, volume, position, pitch, category);
    }

    public static void UpdateLoop(string loopKey, float volumeMultiplier, float pitch)
    {
        AM.UpdateLoopTension(loopKey, volumeMultiplier, pitch);
    }

    public static void StopLoop(string loopKey, float fadeDuration = 0.2f)
    {
        AM.StopLoop(loopKey, fadeDuration);
    }

    public static void PlayFootstep(Vector3 position, bool isSprinting)
    {
        if (AM == null) return;
        AudioClip clip = isSprinting ? AM.footstepSprintClip : AM.footstepWalkClip;
        float pitch = Random.Range(0.92f, 1.08f);
        Play3D(clip, position, volume: isSprinting ? 0.7f : 0.45f, minDistance: 1.5f, maxDistance: 25f, pitch: pitch);
    }

    public static void PlayJump(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.jumpClip, position, volume: 0.75f, minDistance: 2f, maxDistance: 30f, pitch: Random.Range(0.95f, 1.05f));
    }

    public static void PlayLanding(Vector3 position, bool isHeavy)
    {
        if (AM == null) return;
        AudioClip clip = isHeavy ? AM.heavyLandClip : AM.landClip;
        Play3D(clip, position, volume: isHeavy ? 0.95f : 0.65f, minDistance: 2f, maxDistance: 35f, pitch: Random.Range(0.93f, 1.05f));
    }

    public static void PlayDamage(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.damageClip, position, volume: 0.85f, minDistance: 2f, maxDistance: 35f, pitch: Random.Range(0.9f, 1.1f));
    }

    public static void PlayDeath(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.damageClip, position, volume: 1.0f, minDistance: 3f, maxDistance: 45f, pitch: 0.75f);
    }

    public static void PlayShieldActivate(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.shieldActivateClip, position, volume: 0.8f, minDistance: 2f, maxDistance: 30f);
    }

    public static void PlayShieldImpact(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.shieldImpactClip, position, volume: 0.95f, minDistance: 3f, maxDistance: 40f, pitch: Random.Range(0.95f, 1.05f));
    }

    public static void PlayGrappleStretch(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.grappleStretchClip, position, volume: 0.7f, minDistance: 2f, maxDistance: 35f, pitch: Random.Range(0.95f, 1.1f));
    }

    public static void PlayGrappleLatch(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.grappleLatchClip, position, volume: 0.85f, minDistance: 3f, maxDistance: 45f);
    }

    public static void StartGrapplePullLoop(Vector3 position)
    {
        if (AM == null) return;
        StartLoop("GrapplePull", AM.grapplePullLoopClip, volume: 0.65f, position: position, pitch: 1.1f);
    }

    public static void StopGrapplePullLoop()
    {
        StopLoop("GrapplePull", fadeDuration: 0.15f);
    }

    public static void PlayGrappleSnap(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.grappleSnapClip, position, volume: 0.85f, minDistance: 2.5f, maxDistance: 35f, pitch: Random.Range(0.95f, 1.08f));
    }

    public static void PlayCCTVSwitch()
    {
        if (AM == null) return;
        PlaySFX(AM.cctvSwitchClip, volume: 0.6f, pitch: Random.Range(0.95f, 1.05f), category: AudioCategory.UI);
    }

    public static void PlayAbilityActivate(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.abilityActivateClip, position, volume: 0.75f, minDistance: 3f, maxDistance: 40f);
    }

    public static void PlayEnergyWarning()
    {
        if (AM == null) return;
        PlaySFX(AM.energyWarningClip, volume: 0.7f, pitch: 1.0f, category: AudioCategory.UI);
    }

    public static void PlayExplosion(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.explosionClip, position, volume: 1.0f, minDistance: 4f, maxDistance: 60f, pitch: Random.Range(0.92f, 1.04f));
    }

    public static void PlayPushBlast(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.pushBlastClip, position, volume: 0.85f, minDistance: 3f, maxDistance: 45f, pitch: Random.Range(0.95f, 1.08f));
    }

    public static void PlayTriggerBomb(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.triggerBombClip, position, volume: 0.9f, minDistance: 3f, maxDistance: 45f);
    }

    public static void PlayBoulderImpact(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.boulderImpactClip, position, volume: 0.9f, minDistance: 3f, maxDistance: 45f, pitch: Random.Range(0.85f, 1.0f));
    }

    public static void PlaySpikeWarning(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.spikeWarningClip, position, volume: 0.75f, minDistance: 2f, maxDistance: 35f, pitch: 0.7f, category: AudioCategory.Environment);
    }

    public static void PlaySpikeEmergence(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.spikeEmergenceClip, position, volume: 0.9f, minDistance: 3f, maxDistance: 40f, pitch: Random.Range(0.95f, 1.05f), category: AudioCategory.Environment);
    }

    public static void PlayDestruction(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.bridgeDestructionClip, position, volume: 0.95f, minDistance: 4f, maxDistance: 50f, pitch: 0.85f, category: AudioCategory.Environment);
    }

    public static void PlayWaterSplash(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.waterSplashClip, position, volume: 0.95f, minDistance: 3f, maxDistance: 45f, pitch: Random.Range(0.92f, 1.05f));
    }

    public static void StartUnderwaterAmbience()
    {
        if (AM == null) return;
        StartLoop("UnderwaterAmbience", AM.underwaterAmbienceClip, volume: 0.65f, pitch: 0.6f, category: AudioCategory.Environment);
    }

    public static void StopUnderwaterAmbience()
    {
        StopLoop("UnderwaterAmbience", fadeDuration: 0.4f);
    }

    public static void StartHeartbeatLoop(float bpm = 75f)
    {
        if (AM == null) return;
        float pitch = Mathf.Clamp(bpm / 75f, 0.8f, 1.8f);
        StartLoop("RescueHeartbeat", AM.heartbeatLoopClip, volume: 0.85f, pitch: pitch, category: AudioCategory.SFX);
    }

    public static void UpdateHeartbeatTension(float tension01)
    {
        if (AM == null) return;
        float pitch = Mathf.Lerp(1.0f, 1.55f, tension01);
        float volume = Mathf.Lerp(0.7f, 1.0f, tension01);
        UpdateLoop("RescueHeartbeat", volume, pitch);
    }

    public static void StopHeartbeatLoop()
    {
        StopLoop("RescueHeartbeat", fadeDuration: 0.3f);
    }

    public static void PlayDrowningStruggle(bool isRunner)
    {
        if (AM == null) return;
        float pitch = isRunner ? Random.Range(1.1f, 1.3f) : Random.Range(0.85f, 0.98f);
        PlaySFX(AM.drowningStruggleClip, volume: 0.65f, pitch: pitch, category: AudioCategory.SFX);
    }

    public static void PlayLaboonCall(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.laboonCallClip, position, volume: 1.0f, minDistance: 5f, maxDistance: 70f, pitch: 0.65f);
    }

    public static void PlayLaboonSplash(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.laboonSplashClip, position, volume: 1.0f, minDistance: 5f, maxDistance: 70f, pitch: 0.85f);
    }

    public static void StartSkyLaunchWind()
    {
        if (AM == null) return;
        StartLoop("SkyLaunchWind", AM.skyLaunchWindClip, volume: 0.8f, pitch: 1.25f, category: AudioCategory.Environment);
    }

    public static void StopSkyLaunchWind()
    {
        StopLoop("SkyLaunchWind", fadeDuration: 0.3f);
    }

    public static void PlayWhistle(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.whistleClip, position, volume: 0.95f, minDistance: 3f, maxDistance: 45f, pitch: 1.0f);
    }

    public static void PlaySeagullCall(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.seagullCallClip, position, volume: 0.9f, minDistance: 4f, maxDistance: 55f, pitch: Random.Range(0.95f, 1.05f));
    }

    public static void PlaySackLand(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.sackLandClip, position, volume: 0.85f, minDistance: 2f, maxDistance: 35f, pitch: 1.25f);
    }

    public static void PlayHeal(Vector3 position)
    {
        if (AM == null) return;
        Play3D(AM.healPickupClip, position, volume: 1.0f, minDistance: 3f, maxDistance: 45f, pitch: 1.0f);
    }
}
