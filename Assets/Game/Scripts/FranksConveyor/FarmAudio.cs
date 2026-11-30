using System;
using System.Collections.Generic;
using DarkFantasy.Audio;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    internal enum FarmCue : byte { Tie, Portal, Return, Ritual, RopeRelease }

    internal static class FarmAudio
    {
        private static readonly Dictionary<string, AudioClip> clips = new();
        private static readonly Dictionary<string, AudioClip[]> banks = new();

        internal static AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var clip))
                clips[name] = clip = Resources.Load<AudioClip>("FarmAudio/" + name);
            return clip;
        }

        internal static AudioClip Pick(string path, ref AudioClip previous, int preferred = 0)
        {
            if (!banks.TryGetValue(path, out var bank))
            {
                bank = Resources.LoadAll<AudioClip>("FarmAudio/" + path);
                banks[path] = bank;
            }
            if (bank.Length == 0) return null;
            // The auditioned Dirt 5 and Metal 4 lead their banks. The other contacts still vary.
            if (!previous && preferred > 0)
            {
                var first = Clip(path + "/" + preferred);
                if (first) return previous = first;
            }
            int index = UnityEngine.Random.Range(0, bank.Length);
            if (bank.Length > 1 && bank[index] == previous) index = (index + 1) % bank.Length;
            return previous = bank[index];
        }

        internal static byte NextBleat(byte previous)
        {
            int index = UnityEngine.Random.Range(1, 4);
            return (byte)(index == previous ? index % 3 + 1 : index);
        }

        internal static AudioClip Bleat(byte index, AudioClip fallback)
        {
            var clip = Clip("Animals/Voice/" + index);
            return clip ? clip : fallback;
        }

        internal static void World(string cue, Vector3 position, float volume = .55f)
            => PlayWorld(Clip(cue), cue, position, volume);

        internal static void World(AudioClip clip, Vector3 position, float volume = .55f)
        {
            if (clip) PlayWorld(clip, clip.name, position, volume);
        }

        private static void PlayWorld(AudioClip clip, string cue, Vector3 position, float volume)
        {
            if (!clip) return;
            var emitter = new GameObject("Farm sound: " + cue);
            emitter.transform.position = position;
            var source = Source(emitter, true, 15f);
            source.clip = clip;
            source.volume = volume;
            source.Play();
            UnityEngine.Object.Destroy(emitter, clip.length + .05f);
        }

        internal static AudioSource Source(GameObject host, bool spatial, float range)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            GameAudioSettings.RouteSfx(source);
            source.spatialBlend = spatial ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = spatial ? 1.5f : 1f;
            source.maxDistance = range;
            source.dopplerLevel = 0f;
            return source;
        }

        internal static AudioSource Ambience(Transform parent, string cue, Vector3 position, float volume, float range)
        {
            var emitter = new GameObject(cue + " ambience");
            emitter.transform.SetParent(parent);
            emitter.transform.position = position;
            var source = Source(emitter, true, range);
            source.volume = volume;
            source.loop = true;
            source.clip = Clip(cue);
            if (source.clip) source.Play();
            return source;
        }
    }

    internal struct AnimalFootsteps
    {
        private AudioClip previous;
        private AudioSource source;
        private float travelled;

        internal void Advance(GameObject actor, float distance, float stride, string animal)
        {
            if (distance <= .0001f || distance > .25f) return;
            travelled += distance;
            if (travelled < stride) return;
            travelled %= stride;
            var clip = FarmAudio.Pick("Animals/" + animal, ref previous);
            if (!clip) return;
            if (!source) source = FarmAudio.Source(actor, true, 13f);
            source.PlayOneShot(clip, .42f * GameAudioSettings.FootstepGain);
        }
    }
    internal struct HorseFootsteps
    {
        private AnimalFootsteps contact;
        private float surfaceCheck;
        private bool wet;
        private AudioSource gallop;
        private RaycastHit[] groundHits;
        private Renderer[] puddles;

        private static bool IsWet(string name) =>
            name.Contains("mud", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("puddle", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("wallow", StringComparison.OrdinalIgnoreCase);

        internal void Advance(GameObject actor, Vector3 previous, float stride = .33f)
        {
            var position = actor.transform.position;
            float distance = Vector3.ProjectOnPlane(position - previous, Vector3.up).magnitude;
            if (distance <= .0001f || distance > .25f)
            {
                if (gallop) gallop.Stop();
                return;
            }
            if (Time.time >= surfaceCheck)
            {
                surfaceCheck = Time.time + .18f;
                groundHits ??= new RaycastHit[8];
                if (puddles == null)
                {
                    var surfaces = new List<Renderer>();
                    foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                        if (renderer.gameObject.scene == actor.scene && renderer.name.Contains("puddle", StringComparison.OrdinalIgnoreCase))
                            surfaces.Add(renderer);
                    puddles = surfaces.ToArray();
                }
                wet = false;
                foreach (var puddle in puddles)
                {
                    if (!puddle || !puddle.gameObject.activeInHierarchy || !puddle.enabled) continue;
                    var bounds = puddle.bounds;
                    bounds.Expand(new Vector3(.1f, 1.3f, .1f));
                    if (bounds.Contains(position))
                    {
                        wet = true;
                        break;
                    }
                }
                int count = Physics.RaycastNonAlloc(position + Vector3.up * .4f, Vector3.down, groundHits,
                    1.6f, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count && !wet; ++i)
                {
                    var collider = groundHits[i].collider;
                    if (collider.transform.IsChildOf(actor.transform) || groundHits[i].normal.y < .45f) continue;
                    string name = collider.sharedMaterial ? collider.sharedMaterial.name : collider.name;
                    wet = IsWet(name) || IsWet(collider.name);
                }
            }
            if (wet && distance / Mathf.Max(Time.deltaTime, .001f) >= 3.2f)
            {
                if (!gallop)
                {
                    gallop = FarmAudio.Source(actor, true, 15f);
                    gallop.clip = FarmAudio.Clip("HorseMud");
                    gallop.volume = .35f * GameAudioSettings.FootstepGain;
                    gallop.loop = true;
                }
                if (gallop.clip && !gallop.isPlaying) gallop.Play();
                return;
            }
            if (gallop) gallop.Stop();
            contact.Advance(actor, distance, stride, wet ? "HorseWet" : "HorseDry");
        }
    }

}
