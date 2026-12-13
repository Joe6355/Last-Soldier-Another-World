using UnityEngine;
using UnityEngine.Tilemaps;

public class DeadZone : MonoBehaviour
{
    public float damage = 60;
    [SerializeField] private WaveSpawner arenaOwner;
    [SerializeField] private Collider2D safeArea;

    private PlayerController playerController;
    private Collider2D boundary;
    private Tilemap island;
    private float nextDamage;

    private void Start()
    {
        playerController = FindObjectOfType<PlayerController>();
        boundary = GetComponent<Collider2D>();
        if (arenaOwner == null || safeArea == null) return;
        // The red island is drawn in whole cells. Its polygon cuts through
        // some visible shore tiles, especially at the diagonal corners.
        foreach (var map in arenaOwner.transform.root.GetComponentsInChildren<Tilemap>())
            if (map.name == "CrimsonGround") { island = map; break; }
    }

    private void LateUpdate()
    {
        if (arenaOwner == null || !arenaOwner.IsRunning || safeArea == null || playerController == null
            || playerController.hp <= 0 || Time.timeScale <= 0 || YG.YG2.isPauseGame) return;

        Vector3 position = playerController.transform.position;
        if (safeArea.OverlapPoint(position) || (island != null && island.HasTile(island.WorldToCell(position)))) return;

        DamageOnce();
        Vector2 point = safeArea.ClosestPoint(position);
        point += ((Vector2)safeArea.bounds.center - point).normalized * .4f;
        playerController.transform.position = new Vector3(point.x, point.y, position.z);
        var body = playerController.GetComponent<Rigidbody2D>();
        if (body != null) { body.position = point; body.velocity = Vector2.zero; }
    }

    // The player's rotating pickup trigger extends beyond the solid body.
    // On the regular island the water tile collider must contain the centre.
    private void OnTriggerStay2D(Collider2D coll)
    {
        if (safeArea != null || playerController == null || playerController.hp <= 0 ||
            !coll.CompareTag("Player") || !boundary.OverlapPoint(playerController.transform.position)) return;
        DamageOnce();
    }

    private void DamageOnce()
    {
        if (Time.time < nextDamage) return;
        nextDamage = Time.time + 1f;
        playerController.TakeDamage(damage);
    }
}
