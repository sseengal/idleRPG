using UnityEngine;

namespace IdleRPG.Data
{
    /// <summary>
    /// One character's animation frames from a sprite strip (TinyRPG etc.). The unit views animate their
    /// icon <see cref="UnityEngine.UI.Image"/> straight from these arrays - no AnimatorController, no
    /// per-frame scene objects. Idle/Walk loop; Attack/Hurt/Death are one-shots.
    /// Frame count = strip width / 100 (the import policy), so 600x100 Idle = 6 frames.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterArtSet", menuName = "Idle RPG/Data/Character Art Set", order = 2)]
    public sealed class CharacterArtSet : ScriptableObject
    {
        [Header("Frames (order matches the strip, left to right)")]
        public Sprite[] Idle;
        public Sprite[] Walk;
        public Sprite[] Attack01;
        public Sprite[] Attack02;
        public Sprite[] Attack03;
        public Sprite[] Hurt;
        public Sprite[] Death;

        /// <summary>
        /// The character's named SPECIAL strip - Block / Heal / Beam / Spike / Summon - which backs its ability.
        ///
        /// Empty for a character whose ability is a spare attack instead (the Archer and the Lancer use Attack02).
        /// The ability definition says which slot to play, so the art set never has to guess.
        /// </summary>
        public Sprite[] Ability;

        [Header("Playback")]
        [Range(1, 30)] public int IdleFps = 6;
        [Range(1, 30)] public int WalkFps = 8;
        [Range(1, 30)] public int AttackFps = 12;
        [Range(1, 30)] public int HurtFps = 10;
        [Range(1, 30)] public int DeathFps = 10;

        /// <summary>
        /// Playback rate of the special strip. Per clip, not one rate for the whole character: a 4-frame Block and a
        /// 10-frame Summon cannot share a rate without one of them looking wrong (Ability-Plan, decision 8).
        /// </summary>
        [Range(1, 30)] public int AbilityFps = 10;

        [Header("Facing")]
        [Tooltip("Which direction the art was drawn facing. The views combine this with the hero/enemy rule:\nheroes face right, enemies face left - so this flag decides whether a sprite needs a mirror flip.")]
        public bool ArtFacesLeft = false;

        /// <summary>Static first frame for thumbnails and non-animated fallback.</summary>
        public Sprite Poster => Idle != null && Idle.Length > 0 ? Idle[0] : null;

        [Tooltip("Static first idle frame WITHOUT the baked ground shadow, used by the ability buttons. Empty = Poster.")]
        public Sprite NoShadowPoster;

        /// <summary>
        /// Picks the attack strip the character actually has: the FIRST attack, which is the pack's primary swing,
        /// falling back to the second, then the third, then idle.
        ///
        /// The second strip is a longer variant (Archer 12 frames vs 9, Knight 10 vs 7) and its swing reads long and
        /// late, so the primary strip is what the game uses. Whatever this returns is also what the sim's swing
        /// window is measured from (<see cref="SwingSeconds"/>), so the clip and the blow always agree.
        /// </summary>
        /// <summary>Which strip is the ordinary attack: "Attack01" by default (the Mage uses "Attack02").</summary>
        public string BasicAttackSlot = "Attack01";

        public Sprite[] GetAttack()
        {
            Sprite[] primary = FramesFor(string.IsNullOrEmpty(BasicAttackSlot) ? "Attack01" : BasicAttackSlot);

            if (primary != null && primary.Length > 0)
            {
                return primary;
            }

            if (Attack01 != null && Attack01.Length > 0)
            {
                return Attack01;
            }

            if (Attack02 != null && Attack02.Length > 0)
            {
                return Attack02;
            }

            return Attack03 != null && Attack03.Length > 0 ? Attack03 : Idle;
        }

        /// <summary>
        /// Which frame of the attack strip the blow lands on: the strip's most EXTENDED frame (the sword at full
        /// reach, the bow released), measured from the art by the importer and written here.
        ///
        /// Why it is measured and not a fraction: the Knight reaches full extension at frame 3 of 7 and the Archer
        /// releases at frame 6 of 9, so no single fraction fits both. With the hit pinned to the LAST frame the
        /// enemy reacted after the swing's recovery frames (~0.25 s of visible delay for the Knight).
        ///
        /// -1 (or out of range) = fall back to the last frame, which can never land the hit before the swing.
        /// </summary>
        public int StrikeFrame = -1;

        /// <summary>Contact frame of Attack02 (0-based). -1 = not measured, so a move on that strip lands on the last frame.</summary>
        public int Attack02StrikeFrame = -1;

        /// <summary>Contact frame of Attack03 (0-based). -1 = not measured.</summary>
        public int Attack03StrikeFrame = -1;

        /// <summary>
        /// Which special strip the <see cref="Ability"/> frames came from - "Block", "Heal", "Beam", "Spike",
        /// "Summon" - or empty when the character has none. Kept for the log, the validator and debugging.
        /// </summary>
        public string AbilityStrip = "";

        /// <summary>
        /// The ability's strike frame, measured from the pixels exactly like the attack's: the frame the special
        /// reaches its most extended pose, which is where the effect lands. -1 = fall back to the last frame.
        /// </summary>
        public int AbilityStrikeFrame = -1;

        /// <summary>True when this character owns a special strip, so an ability can play its own animation.</summary>
        public bool HasAbility => Ability != null && Ability.Length > 0;

        /// <summary>
        /// How long the special strip takes up to and including its strike frame - the cast window an ability uses,
        /// the same way <see cref="SwingSeconds"/> times an attack.
        /// </summary>
        public float AbilitySeconds
        {
            get
            {
                if (!HasAbility)
                {
                    return 0f;
                }

                int strike = AbilityStrikeFrame >= 0 && AbilityStrikeFrame < Ability.Length
                    ? AbilityStrikeFrame
                    : Ability.Length - 1;

                return (strike + 1) / (float)Mathf.Max(1, AbilityFps);
            }
        }

        /// <summary>
        /// How long this character's swing takes before the blow lands: up to and including its strike frame, at
        /// the strip's native frame rate. The sim uses this as the swing window, so the damage lands the moment the
        /// character's strike pose has played - no trailing delay - instead of on a fixed number of seconds (a
        /// 6-frame and a 12-frame swing differ, and so do their strike frames).
        /// </summary>
        public float SwingSeconds
        {
            get
            {
                Sprite[] attack = GetAttack();
                int frames = attack != null ? attack.Length : 0;

                if (frames == 0)
                {
                    return 0f;
                }

                int strike = StrikeFrameFor(string.IsNullOrEmpty(BasicAttackSlot) ? "Attack01" : BasicAttackSlot);

                if (strike < 0 || strike >= frames)
                {
                    strike = frames - 1;
                }

                return (strike + 1) / (float)Mathf.Max(1, AttackFps);
            }
        }

        /// <summary>
        /// The measured strike frame for a named slot, or -1 when that slot has none.
        ///
        /// Only the primary attack strip and the special (ability) strip are measured from the pixels. A secondary
        /// strip such as "Attack02" has no measured frame yet, so its hit lands on its last frame - correct, never
        /// early. Measuring those is art-importer work (see Docs/Combat-Presentation.md).
        /// </summary>
        public int StrikeFrameFor(string slot)
        {
            switch (slot)
            {
                case "Attack01": return StrikeFrame;
                case "Attack02": return Attack02StrikeFrame;
                case "Attack03": return Attack03StrikeFrame;
                case "Ability": return AbilityStrikeFrame;
                default: return -1;
            }
        }

        /// <summary>
        /// How long one named slot takes up to and including its strike frame, at that slot's own frame rate.
        /// This is the travel window an ability uses, exactly the way <see cref="SwingSeconds"/> times an attack:
        /// the effect lands on the frame the art reaches its most extended pose.
        /// </summary>
        public float SecondsFor(string slot)
        {
            Sprite[] frames = FramesFor(slot);
            int count = frames != null ? frames.Length : 0;

            if (count == 0)
            {
                return 0f;
            }

            int strike = StrikeFrameFor(slot);
            if (strike < 0 || strike >= count)
            {
                strike = count - 1;
            }

            return (strike + 1) / (float)Mathf.Max(1, FpsFor(slot));
        }

        /// <summary>
        /// The frames of one named slot ("Attack02", "Ability"), or an empty array. This is how an ability finds the
        /// clip it plays: the ability definition names a slot, the art set supplies the frames. Never null, so callers
        /// can check Length instead of guarding twice.
        /// </summary>
        public Sprite[] FramesFor(string slot)
        {
            switch (slot)
            {
                case "Idle": return Idle ?? new Sprite[0];
                case "Walk": return Walk ?? new Sprite[0];
                case "Attack01": return Attack01 ?? new Sprite[0];
                case "Attack02": return Attack02 ?? new Sprite[0];
                case "Attack03": return Attack03 ?? new Sprite[0];
                case "Hurt": return Hurt ?? new Sprite[0];
                case "Death": return Death ?? new Sprite[0];
                default: return Ability ?? new Sprite[0];
            }
        }

        /// <summary>
        /// Playback rate that belongs to a named slot. The special strip has its own rate and the attacks share one,
        /// so an ability must ask for the rate of the slot it plays rather than assume the attack rate.
        /// </summary>
        public int FpsFor(string slot)
        {
            switch (slot)
            {
                case "Idle": return IdleFps;
                case "Walk": return WalkFps;
                case "Hurt": return HurtFps;
                case "Death": return DeathFps;
                case "Attack01":
                case "Attack02":
                case "Attack03":
                    return AttackFps;
                default:
                    return AbilityFps;
            }
        }

        public bool HasAnimation => Idle != null && Idle.Length > 0;
    }
}