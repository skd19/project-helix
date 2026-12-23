using Godot;

namespace ProjectHelix.AI;

/// <summary>
/// Lightweight perception helper: vision cone, proximity awareness, LOS raycast,
/// and enemy-to-enemy alert broadcasting. Zero per-frame allocation.
/// </summary>
public static class AiPerception
{
    public static bool HasLineOfSight(PhysicsDirectSpaceState2D space, Vector2 from, Vector2 to, uint obstacleMask = 1u)
    {
        PhysicsRayQueryParameters2D query = PhysicsRayQueryParameters2D.Create(from, to, obstacleMask);
        return space.IntersectRay(query).Count == 0;
    }

    public static bool CanSeeTarget(
        PhysicsDirectSpaceState2D space,
        Vector2 origin,
        float facingAngle,
        Vector2 targetPosition,
        AiProfile profile)
    {
        Vector2 toTarget = targetPosition - origin;
        float distance = toTarget.Length();

        if (distance > profile.VisionRange)
        {
            return false;
        }

        // Close proximity bypasses vision cone (feeling/hearing footsteps behind you)
        if (distance > profile.ProximitySenseRange)
        {
            float halfConeRad = Mathf.DegToRad(profile.VisionConeDegrees * 0.5f);
            float angleDiff = Mathf.Abs(Mathf.AngleDifference(facingAngle, toTarget.Angle()));
            if (angleDiff > halfConeRad)
            {
                return false;
            }
        }

        return HasLineOfSight(space, origin, targetPosition);
    }

    public static void AlertNearbyAllies(SceneTree tree, Node source, Vector2 threatPosition, float radius)
    {
        if (radius <= 0f)
        {
            return;
        }

        Vector2 origin = (source as Node2D)?.GlobalPosition ?? threatPosition;
        foreach (Node node in tree.GetNodesInGroup("enemies"))
        {
            if (node == source || node is not Node2D ally)
            {
                continue;
            }

            if (ally.GlobalPosition.DistanceTo(origin) <= radius && ally.HasMethod("OnAllyAlert"))
            {
                ally.Call("OnAllyAlert", threatPosition);
            }
        }
    }

    public static Vector2 ComputeSeparation(SceneTree tree, Node2D self, float separationRadius)
    {
        if (separationRadius <= 0f)
        {
            return Vector2.Zero;
        }

        Vector2 push = Vector2.Zero;
        float radiusSq = separationRadius * separationRadius;

        foreach (Node node in tree.GetNodesInGroup("enemies"))
        {
            if (node == self || node is not Node2D other)
            {
                continue;
            }

            Vector2 diff = self.GlobalPosition - other.GlobalPosition;
            float distSq = diff.LengthSquared();
            if (distSq > 0.01f && distSq < radiusSq)
            {
                float dist = Mathf.Sqrt(distSq);
                push += (diff / dist) * ((separationRadius - dist) / separationRadius);
            }
        }

        return push;
    }
}
