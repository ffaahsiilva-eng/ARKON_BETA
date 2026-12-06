using UnityEngine;

namespace Arkon
{
    /// Animação procedural do personagem principal.
    /// O modelo não traz clipes, então as poses são construídas quadro a quadro
    /// mirando os ossos do esqueleto: parado respirando, andando, atacando,
    /// atirando e deslizando no dash.
    public class PlayerAnimator : MonoBehaviour
    {
        public Transform visualRoot;
        public float walkSpeed = 4.5f;

        private const float AttackDuration = 0.44f;
        private const float ShootDuration = 0.52f;
        private const float SlideDuration = 0.60f;

        private Transform _spine1, _spine2, _neck, _head;
        private Transform _lClav, _lUpper, _lFore, _lHand;
        private Transform _rClav, _rUpper, _rFore, _rHand;
        private Transform _lThigh, _lCalf, _lFoot, _lToe;
        private Transform _rThigh, _rCalf, _rFoot, _rToe;

        private Quaternion _spine1Rest, _spine2Rest, _neckRest, _headRest;
        private Quaternion _lClavRest, _lUpperRest, _lForeRest, _lHandRest;
        private Quaternion _rClavRest, _rUpperRest, _rForeRest, _rHandRest;
        private Quaternion _lThighRest, _lCalfRest, _lFootRest, _lToeRest;
        private Quaternion _rThighRest, _rCalfRest, _rFootRest, _rToeRest;

        private Vector3 _lastPos;
        private float _speed;
        private float _walkPhase;
        private float _attackTime;
        private float _shootTime;
        private float _slideTime;
        private bool _ready;
        private int _bindAttempts;
        private float _slideVisualOffset;

        public bool IsPlayingAction => _attackTime > 0f || _shootTime > 0f || _slideTime > 0f;

        private void Start()
        {
            if (visualRoot == null) visualRoot = transform;
            Bind();
        }

        /// Reaproveita o modelo já montado (chamado pelo gerador de cena depois do build).
        public void Bind()
        {
            _spine1 = FindBone("Spine01");
            _spine2 = FindBone("Spine02");
            _neck = FindBone("NeckTwist02");
            _head = FindBone("Head");

            _lClav = FindBone("L_Clavicle");
            _lUpper = FindBone("L_Upperarm");
            _lFore = FindBone("L_Forearm");
            _lHand = FindBone("L_Hand");
            _rClav = FindBone("R_Clavicle");
            _rUpper = FindBone("R_Upperarm");
            _rFore = FindBone("R_Forearm");
            _rHand = FindBone("R_Hand");

            _lThigh = FindBone("L_Thigh");
            _lCalf = FindBone("L_Calf");
            _lFoot = FindBone("L_Foot");
            _lToe = FindBone("L_ToeBase");
            _rThigh = FindBone("R_Thigh");
            _rCalf = FindBone("R_Calf");
            _rFoot = FindBone("R_Foot");
            _rToe = FindBone("R_ToeBase");

            _spine1Rest = Rest(_spine1);
            _spine2Rest = Rest(_spine2);
            _neckRest = Rest(_neck);
            _headRest = Rest(_head);
            _lClavRest = Rest(_lClav);
            _lUpperRest = Rest(_lUpper);
            _lForeRest = Rest(_lFore);
            _lHandRest = Rest(_lHand);
            _rClavRest = Rest(_rClav);
            _rUpperRest = Rest(_rUpper);
            _rForeRest = Rest(_rFore);
            _rHandRest = Rest(_rHand);
            _lThighRest = Rest(_lThigh);
            _lCalfRest = Rest(_lCalf);
            _lFootRest = Rest(_lFoot);
            _lToeRest = Rest(_lToe);
            _rThighRest = Rest(_rThigh);
            _rCalfRest = Rest(_rCalf);
            _rFootRest = Rest(_rFoot);
            _rToeRest = Rest(_rToe);

            _lastPos = transform.position;
            _ready = _lThigh != null && _rThigh != null && _spine1 != null;
            if (!_ready) Debug.LogWarning("PlayerAnimator: esqueleto não encontrado no modelo.");
        }

        public void TriggerAttack() { _attackTime = AttackDuration; }
        public void TriggerShoot() { _shootTime = ShootDuration; }
        public void TriggerSlide() { _slideTime = SlideDuration; }

        private Transform FindBone(string boneName)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i].name == boneName) return all[i];
            return null;
        }

        private static Quaternion Rest(Transform t) => t != null ? t.localRotation : Quaternion.identity;

        private void LateUpdate()
        {
            if (!_ready)
            {
                // O modelo pode chegar depois do Start (instância de prefab na cena).
                if (_bindAttempts < 40)
                {
                    _bindAttempts++;
                    Bind();
                }
                if (!_ready) return;
            }

            float dt = Mathf.Max(Time.deltaTime, 0.0001f);            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            delta.y = 0f;
            _speed = Mathf.Lerp(_speed, delta.magnitude / dt, 12f * dt);
            if (_speed < 0.08f) _speed = 0f;

            // ciclo de caminhada
            float gait = Mathf.Clamp01(_speed / Mathf.Max(0.1f, walkSpeed));
            _walkPhase += _speed * 2.1f * dt;

            if (_attackTime > 0f) _attackTime = Mathf.Max(0f, _attackTime - dt);
            if (_shootTime > 0f) _shootTime = Mathf.Max(0f, _shootTime - dt);
            if (_slideTime > 0f) _slideTime = Mathf.Max(0f, _slideTime - dt);

            if (_spine1 != null) _spine1.localRotation = _spine1Rest;
            if (_spine2 != null) _spine2.localRotation = _spine2Rest;
            if (_neck != null) _neck.localRotation = _neckRest;
            if (_head != null) _head.localRotation = _headRest;
            if (_lClav != null) _lClav.localRotation = _lClavRest;
            if (_lUpper != null) _lUpper.localRotation = _lUpperRest;
            if (_lFore != null) _lFore.localRotation = _lForeRest;
            if (_lHand != null) _lHand.localRotation = _lHandRest;
            if (_rClav != null) _rClav.localRotation = _rClavRest;
            if (_rUpper != null) _rUpper.localRotation = _rUpperRest;
            if (_rFore != null) _rFore.localRotation = _rForeRest;
            if (_rHand != null) _rHand.localRotation = _rHandRest;
            if (_lThigh != null) _lThigh.localRotation = _lThighRest;
            if (_lCalf != null) _lCalf.localRotation = _lCalfRest;
            if (_lFoot != null) _lFoot.localRotation = _lFootRest;
            if (_lToe != null) _lToe.localRotation = _lToeRest;
            if (_rThigh != null) _rThigh.localRotation = _rThighRest;
            if (_rCalf != null) _rCalf.localRotation = _rCalfRest;
            if (_rFoot != null) _rFoot.localRotation = _rFootRest;
            if (_rToe != null) _rToe.localRotation = _rToeRest;

            float breathe = Mathf.Sin(Time.time * 1.9f);
            float idleArm = 1f - gait;

            // desfaz o rebaixamento do deslize aplicado no quadro anterior
            if (visualRoot != null && Mathf.Abs(_slideVisualOffset) > 0.0001f)
            {
                Vector3 lp0 = visualRoot.localPosition;
                lp0.y += _slideVisualOffset;
                visualRoot.localPosition = lp0;
                _slideVisualOffset = 0f;
            }

            // ---------------- braços
            Vector3 lUpperDir = new Vector3(-0.30f, -0.95f, 0.03f);
            Vector3 rUpperDir = new Vector3(0.30f, -0.95f, 0.03f);
            Vector3 lForeDir = new Vector3(-0.16f, -0.95f, 0.26f);
            Vector3 rForeDir = new Vector3(0.16f, -0.95f, 0.26f);
            Vector3 lHandDir = new Vector3(-0.05f, -1f, 0.10f);
            Vector3 rHandDir = new Vector3(0.05f, -1f, 0.10f);

            // braços acompanham o passo, opostos às pernas
            float swing = Mathf.Sin(_walkPhase);
            lUpperDir += new Vector3(0f, 0f, -swing * 0.55f * gait);
            rUpperDir += new Vector3(0f, 0f, swing * 0.55f * gait);
            lForeDir += new Vector3(0f, 0f, -swing * 0.20f * gait);
            rForeDir += new Vector3(0f, 0f, swing * 0.20f * gait);
            lUpperDir += new Vector3(0f, 0f, breathe * 0.012f * idleArm);
            rUpperDir += new Vector3(0f, 0f, breathe * 0.012f * idleArm);

            float twist = 0f;

            // ---------------- ataque (corte diagonal)
            float attackWeight = Weight(_attackTime, AttackDuration);
            if (attackWeight > 0f)
            {
                float p = 1f - _attackTime / AttackDuration;
                Vector3 wind = new Vector3(0.42f, 0.92f, -0.36f);
                Vector3 strike = new Vector3(-0.34f, -0.72f, 0.60f);
                Vector3 actUpper = p < 0.34f
                    ? Vector3.Lerp(rUpperDir, wind, Sm(p / 0.34f))
                    : p < 0.62f
                        ? Vector3.Lerp(wind, strike, Sm((p - 0.34f) / 0.28f))
                        : Vector3.Lerp(strike, rUpperDir, Sm((p - 0.62f) / 0.38f));

                Vector3 actFore = p < 0.34f
                    ? Vector3.Lerp(rForeDir, new Vector3(0.28f, 0.94f, -0.20f), Sm(p / 0.34f))
                    : p < 0.62f
                        ? Vector3.Lerp(new Vector3(0.28f, 0.94f, -0.20f), new Vector3(-0.30f, -0.80f, 0.52f), Sm((p - 0.34f) / 0.28f))
                        : Vector3.Lerp(new Vector3(-0.30f, -0.80f, 0.52f), rForeDir, Sm((p - 0.62f) / 0.38f));

                rUpperDir = Vector3.Lerp(rUpperDir, actUpper, attackWeight);
                rForeDir = Vector3.Lerp(rForeDir, actFore, attackWeight);
                lUpperDir += new Vector3(0.06f, 0.10f, -0.16f) * attackWeight;
                twist -= 26f * attackWeight * (p < 0.5f ? Sm(p / 0.5f) : 1f - Sm((p - 0.5f) / 0.5f));
            }

            // ---------------- tiro (lança prateada)
            float shootWeight = Weight(_shootTime, ShootDuration);
            if (shootWeight > 0f)
            {
                float p = 1f - _shootTime / ShootDuration;
                float raise = p < 0.3f ? Sm(p / 0.3f) : (p > 0.7f ? 1f - Sm((p - 0.7f) / 0.3f) : 1f);
                Vector3 aimUpper = new Vector3(0.26f, 0.18f, 0.95f);
                Vector3 aimFore = new Vector3(0.10f, 0.06f, 0.99f);
                rUpperDir = Vector3.Lerp(rUpperDir, aimUpper, shootWeight * raise);
                rForeDir = Vector3.Lerp(rForeDir, aimFore, shootWeight * raise);
                lUpperDir = Vector3.Lerp(lUpperDir, new Vector3(-0.04f, -0.10f, 0.99f), shootWeight * raise);
                lForeDir = Vector3.Lerp(lForeDir, new Vector3(0.02f, 0f, 1f), shootWeight * raise);
                twist += 12f * shootWeight * raise;
            }

            // ---------------- deslize do dash
            float slideWeight = Weight(_slideTime, SlideDuration);
            Vector3 spineBaseDir = Vector3.up + new Vector3(0f, 0f, breathe * 0.02f * idleArm);
            Vector3 lThighDir = new Vector3(-0.11f, -1f, 0.04f);
            Vector3 rThighDir = new Vector3(0.11f, -1f, 0.04f);
            Vector3 lCalfDir = new Vector3(0.02f, -1f, -0.10f);
            Vector3 rCalfDir = new Vector3(-0.02f, -1f, -0.10f);

            // pernas no passo
            lThighDir += new Vector3(0f, 0f, swing * 0.60f * gait);
            rThighDir += new Vector3(0f, 0f, -swing * 0.60f * gait);
            lCalfDir += new Vector3(0f, 0f, Mathf.Max(0f, -swing) * 0.95f * gait);
            rCalfDir += new Vector3(0f, 0f, Mathf.Max(0f, swing) * 0.95f * gait);

            if (slideWeight > 0f)
            {
                float p = 1f - _slideTime / SlideDuration;
                float low = p < 0.25f ? Sm(p / 0.25f) : (p > 0.7f ? 1f - Sm((p - 0.7f) / 0.3f) : 1f);
                spineBaseDir = Vector3.Lerp(spineBaseDir, new Vector3(0f, 0.42f, 0.91f), slideWeight * low);
                lThighDir = Vector3.Lerp(lThighDir, new Vector3(-0.30f, -0.62f, 0.72f), slideWeight * low);
                lCalfDir = Vector3.Lerp(lCalfDir, new Vector3(-0.12f, -0.96f, 0.25f), slideWeight * low);
                rThighDir = Vector3.Lerp(rThighDir, new Vector3(0.28f, -0.86f, -0.44f), slideWeight * low);
                rCalfDir = Vector3.Lerp(rCalfDir, new Vector3(0.10f, -0.72f, -0.69f), slideWeight * low);
                lUpperDir = Vector3.Lerp(lUpperDir, new Vector3(-0.40f, -0.60f, -0.70f), slideWeight * low);
                rUpperDir = Vector3.Lerp(rUpperDir, new Vector3(0.45f, -0.65f, -0.60f), slideWeight * low);
                lForeDir = Vector3.Lerp(lForeDir, new Vector3(-0.26f, -0.72f, -0.64f), slideWeight * low);
                rForeDir = Vector3.Lerp(rForeDir, new Vector3(0.30f, -0.76f, -0.58f), slideWeight * low);
            }

            // ---------------- aplica
            Quaternion rot = visualRoot != null ? visualRoot.rotation : transform.rotation;

            Aim(_spine1, _spine2, rot * spineBaseDir);
            Aim(_spine2, _neck, rot * spineBaseDir);
            Aim(_neck, _head != null ? _head : null, rot * spineBaseDir);

            Aim(_lUpper, _lFore, rot * lUpperDir);
            Aim(_rUpper, _rFore, rot * rUpperDir);
            Aim(_lFore, _lHand, rot * lForeDir);
            Aim(_rFore, _rHand, rot * rForeDir);
            Aim(_lHand, _lHand != null && _lHand.childCount > 0 ? _lHand.GetChild(0) : null, rot * lHandDir);
            Aim(_rHand, _rHand != null && _rHand.childCount > 0 ? _rHand.GetChild(0) : null, rot * rHandDir);

            Aim(_lThigh, _lCalf, rot * lThighDir);
            Aim(_rThigh, _rCalf, rot * rThighDir);
            Aim(_lCalf, _lFoot, rot * lCalfDir);
            Aim(_rCalf, _rFoot, rot * rCalfDir);
            Vector3 footDir = new Vector3(0f, -0.28f, 1f);
            Aim(_lFoot, _lToe, rot * footDir);
            Aim(_rFoot, _rToe, rot * footDir);

            if (Mathf.Abs(twist) > 0.01f)
            {
                _spine1.rotation = Quaternion.AngleAxis(twist * 0.45f, _spine1.up) * _spine1.rotation;
                _spine2.rotation = Quaternion.AngleAxis(twist * 0.55f, _spine2.up) * _spine2.rotation;
            }

            // respiração e leve inclinação da cabeça
            if (_head != null)
                _head.rotation = _head.rotation * Quaternion.Euler(breathe * 1.6f * idleArm, 0f, 0f);
            if (_spine2 != null)
                _spine2.rotation = _spine2.rotation * Quaternion.Euler(breathe * 0.9f * idleArm, 0f, 0f);

            // no deslize o corpo abaixa junto com as pernas
            if (slideWeight > 0f && visualRoot != null)
            {
                _slideVisualOffset = 0.36f * slideWeight;
                Vector3 lp = visualRoot.localPosition;
                lp.y -= _slideVisualOffset;
                visualRoot.localPosition = lp;
            }
        }

        private static void Aim(Transform bone, Transform child, Vector3 worldDir)
        {
            if (bone == null || child == null) return;
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-6f || worldDir.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, worldDir.normalized) * bone.rotation;
        }

        private static float Weight(float timeLeft, float duration)
        {
            if (timeLeft <= 0f) return 0f;
            float p = 1f - timeLeft / duration;
            // satura rápido: a pose da ação domina quase toda a duração
            return Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI) * 2.6f);
        }

        private static float Sm(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
