using UnityEngine;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;

[TaskCategory("MyTasks")]
[TaskDescription("Turret rotates towards target")]

public class TurretSeekTarget : Action
{
	public SharedTransform target;
	public SharedBool instantAim;
	Turret turret;

	bool hasRotated;

	public override void OnAwake()
	{
		turret = GetComponent<Turret>();
	}

	public override void OnStart()
	{
		hasRotated = false;
		if (target.Value == null || turret == null) return;

		turret.RotateTowards(target.Value.position, () => hasRotated = true);

		if (instantAim != null && instantAim.Value)
		{
			ForceInstantAlignment();
			hasRotated = true;
		}
	}

	public override TaskStatus OnUpdate()
	{
		if (!target.Value) return TaskStatus.Failure;
		return hasRotated? TaskStatus.Success:TaskStatus.Running;
	}

	void ForceInstantAlignment()
	{
		Transform head = turret.m_TurretHead ? turret.m_TurretHead : turret.transform;
		Vector3 aimDirection = target.Value.position - head.position;
		if (aimDirection.sqrMagnitude < 0.0001f) return;
		head.rotation = Quaternion.LookRotation(aimDirection.normalized);
	}

}
