using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    public int damage = 1;
    public float attackCooldown = 1.2f;
    public float knockbackForce = 9f;

    private Transform playerTransform;
    private Health playerHealth;
    private float nextAttackTime;
    private EnemyFollow enemyFollow;

    private void Start()
    {
        enemyFollow = GetComponent<EnemyFollow>();
        FindPlayer();
    }

    private void Update()
    {
        if (playerTransform == null || playerHealth == null)
        {
            FindPlayer();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryDamagePlayer(collision.collider);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryDamagePlayer(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        TryDamagePlayer(collision);
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        TryDamagePlayer(collision);
    }

    private void FindPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            return;
        }

        playerTransform = player.transform;
        playerHealth = player.GetComponent<Health>();
    }

    private void TryDamagePlayer(Component collisionSource)
    {
        if (collisionSource == null)
        {
            return;
        }

        if (playerTransform == null || playerHealth == null)
        {
            FindPlayer();
            if (playerTransform == null || playerHealth == null)
            {
                return;
            }
        }

        if (!IsPlayerContact(collisionSource))
        {
            return;
        }

        if (Time.time < nextAttackTime || playerHealth.CurrentHp <= 0)
        {
            return;
        }

        if (!playerHealth.TryTakeDamage(damage))
        {
            return;
        }

        if (enemyFollow != null && playerTransform != null)
        {
            enemyFollow.ApplyContactKnockback(playerTransform.position, knockbackForce);
        }

        nextAttackTime = Time.time + attackCooldown;
    }

    private bool IsPlayerContact(Component collisionSource)
    {
        if (collisionSource.CompareTag("Player"))
        {
            return true;
        }

        if (collisionSource is Collider2D collider)
        {
            if (collider.attachedRigidbody != null && collider.attachedRigidbody.CompareTag("Player"))
            {
                return true;
            }

            Transform root = collider.transform.root;
            return root != null && root.CompareTag("Player");
        }

        return false;
    }
}
