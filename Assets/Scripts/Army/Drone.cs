using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class Drone : ArmyElement, IShoot
{
    [SerializeField] GameObject m_MissilePrefab;
    [SerializeField] Transform[] m_MissileSpawnPos;
    NavMeshAgent m_NavMeshAgent;
    Transform m_Transform;
    int m_NextMissileSpawnIndex = 0;

    private void Awake()
    {
        m_Transform = transform;
        m_NavMeshAgent = GetComponent<NavMeshAgent>();
    }

    public void Shoot()
    {
        if (m_MissileSpawnPos == null || m_MissileSpawnPos.Length == 0 || m_MissilePrefab == null)
        {
            return;
        }

        for (int i = 0; i < m_MissileSpawnPos.Length; i++)
        {
            Transform missileSpawnPos = m_MissileSpawnPos[i];
            SpawnMissile(missileSpawnPos, Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized);
        }
    }

    public void ShootTowards(Vector3 targetPosition, bool singleBarrel = true)
    {
        Vector3 direction = (targetPosition - transform.position).normalized;
        ShootDirectional(direction, singleBarrel);
    }

    public void ShootDirectional(Vector3 direction, bool singleBarrel)
    {
        if (m_MissileSpawnPos == null || m_MissileSpawnPos.Length == 0 || m_MissilePrefab == null)
        {
            return;
        }

        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        }
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = transform.forward;
        }

        if (singleBarrel)
        {
            Transform spawnPos = m_MissileSpawnPos[m_NextMissileSpawnIndex % m_MissileSpawnPos.Length];
            m_NextMissileSpawnIndex++;
            SpawnMissile(spawnPos, direction);
        }
        else
        {
            for (int i = 0; i < m_MissileSpawnPos.Length; i++)
            {
                SpawnMissile(m_MissileSpawnPos[i], direction);
            }
        }
    }

    void SpawnMissile(Transform missileSpawnPos, Vector3 direction)
    {
        if (missileSpawnPos == null || direction.sqrMagnitude < 0.0001f || m_MissilePrefab == null)
        {
            return;
        }

        GameObject newMissileGO = Instantiate(m_MissilePrefab, missileSpawnPos.position, Quaternion.LookRotation(direction));
        newMissileGO.tag = gameObject.tag;
        Missile missile = newMissileGO.GetComponent<Missile>();
        if (missile != null && m_NavMeshAgent != null)
        {
            missile.SetStartSpeed(m_NavMeshAgent.speed);
        }
    }

    public void Die()
    {
        ArmyManager.ArmyElementHasBeenKilled(gameObject);
        Destroy(gameObject);
    }
}
