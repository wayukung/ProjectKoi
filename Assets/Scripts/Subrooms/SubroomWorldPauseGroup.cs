using System.Collections.Generic;
using UnityEngine;

namespace KoiGame.Subrooms
{
    public sealed class SubroomWorldPauseGroup : MonoBehaviour
    {
        [SerializeField] private Behaviour[] behaviours = new Behaviour[0];
        [SerializeField] private Rigidbody2D[] bodies = new Rigidbody2D[0];
        [SerializeField] private SubroomShaderPauseParticipant[] shaderParticipants = new SubroomShaderPauseParticipant[0];
        private readonly Dictionary<Behaviour, bool> behaviourStates = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<Rigidbody2D, bool> bodyStates = new Dictionary<Rigidbody2D, bool>();
        private bool paused;

        public bool IsPaused => paused;

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            if (value)
            {
                behaviourStates.Clear();
                bodyStates.Clear();
                foreach (var behaviour in behaviours)
                {
                    if (behaviour == null) continue;
                    behaviourStates[behaviour] = behaviour.enabled;
                    behaviour.enabled = false;
                }
                foreach (var body in bodies)
                {
                    if (body == null) continue;
                    bodyStates[body] = body.simulated;
                    body.simulated = false;
                }
                foreach (var participant in shaderParticipants)
                    if (participant != null) participant.SetPaused(true);
            }
            else
            {
                foreach (var pair in behaviourStates)
                    if (pair.Key != null) pair.Key.enabled = pair.Value;
                foreach (var pair in bodyStates)
                    if (pair.Key != null) pair.Key.simulated = pair.Value;
                foreach (var participant in shaderParticipants)
                    if (participant != null) participant.SetPaused(false);
                behaviourStates.Clear();
                bodyStates.Clear();
            }
        }

        private void OnDisable()
        {
            if (paused) SetPaused(false);
        }
    }
}
