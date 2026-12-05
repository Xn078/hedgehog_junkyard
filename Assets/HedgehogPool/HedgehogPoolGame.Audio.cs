using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HedgehogPool
{
    public partial class HedgehogPoolGame
    {
        // ------------------------------------------------------------------ music + sound effects 
        static AudioSource music;
        const float MusicVolume = 0.25f;

        void StartMusic()
        {
            if (music != null) return;   // already playing: never restart it
            var clip = Resources.Load<AudioClip>("Music/Scrap Hedgehog Clank");
            if(clip == null) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            music=go.AddComponent<AudioSource>();
            music.clip = clip;
            music.loop=true;
            music.volume=MusicVolume;
            music.playOnAwake = false;
            music.Play();
        }

        // sound effects hook: plays Resources/SFX/<name> once. Does nothing if that file isn't there yet
        AudioSource sfx;
        int pullTick;   // SFX: which quarter of the pull last clicked
        readonly Dictionary<string, AudioClip> sfxCache=new Dictionary<string, AudioClip>();

        void PlaySfx(string name, float volume = 1f)
        {
            if (!sfxCache.TryGetValue(name, out var clip))
            { 
                clip = Resources.Load<AudioClip>("SFX/" + name);
                sfxCache[name] = clip;   // remembers "missing" too, so it doesn't keep looking
            }
            if(clip == null) return;
            if(sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; }
            sfx.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            while (volume > 1f) { sfx.PlayOneShot(clip,1f); volume -= 1f; }
            if (volume > 0f) sfx.PlayOneShot(clip, volume);
        }

        // how "real" the enemies are on this level. Level 1 is all robot
        float levelReal;   // from the level plan: 0 = everything robot
        float RollRealness() => levelReal;   // same for every enemy on the level
        int levelRealParts;                  // how many parts are real on this level (see LevelRealParts)
        static readonly string[] WolfRealOrder = { "fleg_near", "hleg_near", "fleg_far", "hleg_far", "tail", "head", "body" };   // the body last
        static readonly string[] HumanRealOrder = { "leg_near", "leg_far", "arm_near", "arm_far", "head", "torso" };

        Transform NewKitRoot(Animal a)
        {
            a.sr.enabled = false;   // the layers draw the enemy instead
            var rootGo = new GameObject("Kit");
            rootGo.transform.SetParent(a.body, false);
            a.kitRoot = rootGo.transform;
            a.group = rootGo.AddComponent<UnityEngine.Rendering.SortingGroup>();
            a.group.sortingOrder = 10;
            return a.kitRoot;
        }

        Transform AddKitLayer(Transform root, string name, Sprite spr, Vector2 pv, Vector2 rootPivot, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3((pv.x - rootPivot.x) / wolfPpu, -(pv.y - rootPivot.y) / wolfPpu, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingOrder = order;
            if(mat != null) sr.sharedMaterial = mat; 
            return go.transform;
        }
    }
}
