using UnityEngine;

namespace TowerClimber.Gameplay
{
    public class PlayerAnimator : MonoBehaviour
    {
        Animator anim;
        CharacterController cc;
        PlayerController pc;
        PlayerCombat combat;

        Transform root;
        void Awake()
        {
            anim = GetComponent<Animator>();
            cc = GetComponentInParent<CharacterController>();
            pc = GetComponentInParent<PlayerController>();
            combat = GetComponentInParent<PlayerCombat>();
            root = pc.transform;
        }

        void Update()
        {
            Vector3 v = cc.velocity; v.y = 0;
            Vector3 local = root.InverseTransformDirection(v) / pc.moveSpeed;
            local = Vector3.ClampMagnitude(local, 1f);   // dodge is faster than moveSpeed
            anim.SetFloat("MoveX", local.x, 0.1f, Time.deltaTime);
            anim.SetFloat("MoveZ", local.z, 0.1f, Time.deltaTime);
        }

        void OnEnable()
        {
            combat.OnSwing += () => anim.SetTrigger("Attack");
            pc.OnDodge += () => anim.SetTrigger("Dodge");
        }

    }
}