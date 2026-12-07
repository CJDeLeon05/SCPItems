using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SCPItems
{
    /// <summary>
    /// Host: monsters that already had a cap wearer as their target let go of them. The game's "can't see this player"
    /// list stops new sightings, but many monsters keep their own target and their own line-of-sight checks once they
    /// have one (the bomb thrower would follow and bomb a wearer forever). Checked a few times a second while anyone
    /// is hidden, for each monster known to hold on; each is turned back the way its own code does it.
    /// </summary>
    internal static class LoseWearer
    {
        static float next;

        internal static void Tick()
        {
            if (!Unnoticed.Any || !SemiFunc.IsMasterClientOrSingleplayer() || Time.time < next) return;
            next = Time.time + 0.2f;
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null) return;
            try { ClearDirectors(); } catch (Exception ex) { Plugin.Log.LogDebug("SCP-268: pack directors: " + ex.Message); }
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e) continue;
                try { Drop(e); }
                catch (Exception ex) { Plugin.Log.LogDebug($"SCP-268: couldn't turn {parent.name} away: {ex.Message}"); }
            }
        }

        static void Drop(Enemy e)
        {
            // A wearer's "seen this many frames" count never resets (the game skips them before the reset): zero it.
            if (e.HasVision && e.Vision && e.Vision.VisionsTriggered != null)
                foreach (var p in Hidden()) if (p.photonView && e.Vision.VisionsTriggered.ContainsKey(p.photonView.ViewID)) e.Vision.VisionsTriggered[p.photonView.ViewID] = 0;

            var go = e.gameObject;
            if (go.TryGetComponent(out EnemyBombThrower bomb))
            {
                if (Hides(bomb.playerTarget)) { Call(bomb, "UpdateState", "Idle"); Call(bomb, "UpdatePlayerTarget", null); }
                var head = Get<EnemyBombThrowerHead>(bomb, "head");
                if (head && Hides(head.playerTarget)) Call(head, "UpdatePlayerTarget", null);
            }
            if (go.TryGetComponent(out EnemyShadow shadow) && (Hides(Get<PlayerAvatar>(shadow, "playerTarget")) || Hides(Get<PlayerAvatar>(shadow, "actualPlayerTarget"))))
            {
                Set(shadow, "annoyed", false); Set(shadow, "actualPlayerTarget", null);
                Call(shadow, "UpdatePlayerTarget", null);
            }
            if (go.TryGetComponent(out EnemySlowMouth mouth) && Hides(Get<PlayerAvatar>(mouth, "playerTarget")))
            {
                var s = mouth.currentState;
                if (s == EnemySlowMouth.State.Attached) Set(mouth, "attachedTimer", 0f);
                else if (s == EnemySlowMouth.State.Notice || s == EnemySlowMouth.State.Attack || s == EnemySlowMouth.State.GoToPlayer ||
                         s == EnemySlowMouth.State.GoToPlayerOver || s == EnemySlowMouth.State.GoToPlayerUnder) mouth.UpdateState(EnemySlowMouth.State.Leave);
            }
            if (go.TryGetComponent(out EnemyDuck duck) && Hides(Get<PlayerAvatar>(duck, "playerTarget")))
            {
                var s = duck.currentState;
                if (s == EnemyDuck.State.GoToPlayerOver || s == EnemyDuck.State.GoToPlayerUnder) Call(duck, "UpdateState", "MoveBackToNavmesh");
                else if (s == EnemyDuck.State.Transform || s == EnemyDuck.State.ChaseNavmesh || s == EnemyDuck.State.ChaseTowards || s == EnemyDuck.State.ChaseMoveBack) Call(duck, "UpdateState", "DeTransform");
                else if (s == EnemyDuck.State.Notice || s == EnemyDuck.State.GoToPlayer) Call(duck, "UpdateState", "Idle");
            }
            if (go.TryGetComponent(out EnemyElsa elsa) && Hides(Get<PlayerAvatar>(elsa, "playerTarget")))
            {
                float max = Get<float>(elsa, "chaseTimerMax");
                if (Get<float>(elsa, "chaseTimer") < max) Set(elsa, "chaseTimer", max);
            }
            if (go.TryGetComponent(out EnemyHeadGrabber grabber) && Hides(grabber.playerTarget))
            {
                Set(grabber, "nearbyHeadLogic", false);
                Call(grabber, "UpdatePlayerTarget", null);
            }
            // These check for a missing target themselves and go idle or leave: just clear it.
            if (go.TryGetComponent(out EnemyBirthdayBoy birthday) && Hides(birthday.playerTarget)) birthday.playerTarget = null;
            if (go.TryGetComponent(out EnemySpinny spinny) && Hides(spinny.playerTarget)) spinny.playerTarget = null;
            if (go.TryGetComponent(out EnemyTricycle trike))
            {
                if (Hides(trike.playerTarget)) trike.playerTarget = null;
                if (Hides(Get<PlayerAvatar>(trike, "isBlockedByPlayerAvatar"))) Set(trike, "isBlockedByPlayerAvatar", null);
            }
            Clear<EnemyAnimal>(go); Clear<EnemyHidden>(go); Clear<EnemyValuableThrower>(go);
        }

        static void Clear<T>(GameObject go) where T : Component
        {
            if (go.TryGetComponent(out T c) && Hides(Get<PlayerAvatar>(c, "playerTarget"))) Set(c, "playerTarget", null);
        }

        /// <summary>The Banger and gnome packs share one target through their director.</summary>
        static void ClearDirectors()
        {
            var bang = EnemyBangDirector.instance;
            if (bang && Hides(bang.playerTarget)) bang.playerTarget = null;
            var gnome = EnemyGnomeDirector.instance;
            if (gnome && Hides(Get<PlayerAvatar>(gnome, "playerTarget"))) Set(gnome, "playerTarget", null);
        }

        static IEnumerable<PlayerAvatar> Hidden()
        {
            if (!GameDirector.instance) yield break;
            foreach (var p in GameDirector.instance.PlayerList) if (Unnoticed.Is(p)) yield return p;
        }

        static bool Hides(PlayerAvatar p) => p && Unnoticed.Is(p);

        // ------------------------------------------------------------------ reflection, cached

        static readonly Dictionary<(Type, string), FieldInfo> fields = new Dictionary<(Type, string), FieldInfo>();
        static readonly Dictionary<(Type, string), MethodInfo> methods = new Dictionary<(Type, string), MethodInfo>();

        static FieldInfo Field(object o, string name)
        {
            var key = (o.GetType(), name);
            if (!fields.TryGetValue(key, out var f)) fields[key] = f = AccessTools.Field(o.GetType(), name);
            return f;
        }

        static T Get<T>(object o, string name)
        {
            var v = Field(o, name)?.GetValue(o);
            return v is T t ? t : default;
        }

        static void Set(object o, string name, object value) => Field(o, name)?.SetValue(o, value);

        /// <summary>Calls a one-argument method; a string argument names a value of its enum parameter.</summary>
        static void Call(object o, string name, object arg)
        {
            var key = (o.GetType(), name);
            if (!methods.TryGetValue(key, out var m))
            {
                m = null;
                foreach (var c in AccessTools.GetDeclaredMethods(o.GetType()))
                    if (c.Name == name && c.GetParameters().Length == 1) { m = c; break; }
                methods[key] = m;
            }
            if (m == null) return;
            var type = m.GetParameters()[0].ParameterType;
            if (arg is string s && type.IsEnum) arg = Enum.Parse(type, s);
            m.Invoke(o, new[] { arg });
        }
    }
}
