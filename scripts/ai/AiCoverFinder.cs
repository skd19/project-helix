using Godot;

namespace ProjectHelix.AI;

/// <summary>
/// Fast, mobile-friendly 2D cover position evaluator inspired by Tarkov/Zero Sievert.
/// Samples positions behind obstacles in the "cover" group and selects the best spot
/// that blocks line-of-sight from the threat while staying close to the NPC.
/// </summary>
public static class AiCoverFinder
{
    private const float CoverOffset = 56f;

    public static Vector2? FindBestCover(
        SceneTree tree,
        PhysicsDirectSpaceState2D space,
        Vector2 npcPosition,
        Vector2 threatPosition,
        float searchRadius)
    {
        Vector2? bestPos = null;
        float bestScore = float.NegativeInfinity;

        foreach (Node node in tree.GetNodesInGroup("cover"))
        {
            if (node is not Node2D obstacle)
            {
                continue;
            }

            float distToObstacle = npcPosition.DistanceTo(obstacle.GlobalPosition);
            if (distToObstacle > searchRadius)
            {
                continue;
            }

            // Candidate spot directly behind the obstacle relative to the threat
            Vector2 awayFromThreat = (obstacle.GlobalPosition - threatPosition).Normalized();
            Vector2 candidate = obstacle.GlobalPosition + awayFromThreat * CoverOffset;

            // Verify this spot actually hides the NPC from the threat
            bool blocked = !AiPerception.HasLineOfSight(space, candidate, threatPosition);
            if (!blocked)
            {
                continue;
            }

            // Verify NPC isn't picking a spot way too close to the threat
            float distFromThreat = candidate.DistanceTo(threatPosition);
            if (distFromThreat < 110f)
            {
                continue;
            }

            float distToNpc = candidate.DistanceTo(npcPosition);
            // Prefer closer cover that maintains a comfortable tactical distance
            float score = 260f - distToNpc + Mathf.Min(distFromThreat, 320f) * 0.35f;

            if (score > bestScore)
            {
                bestScore = score;
                bestPos = candidate;
            }
        }

        return bestPos;
    }

    /// <summary>
    /// Computes a lateral peek offset from behind cover toward the threat so the NPC can shoot.
    /// </summary>
    public static Vector2 ComputePeekPosition(
        PhysicsDirectSpaceState2D space,
        Vector2 coverPosition,
        Vector2 threatPosition,
        float peekSideSign)
    {
        Vector2 toThreat = (threatPosition - coverPosition).Normalized();
        Vector2 side = new(-toThreat.Y, toThreat.X);
        Vector2 candidate = coverPosition + side * (58f * peekSideSign);

        if (AiPerception.HasLineOfSight(space, candidate, threatPosition))
        {
            return candidate;
        }

        Vector2 opposite = coverPosition - side * (58f * peekSideSign);
        return AiPerception.HasLineOfSight(space, opposite, threatPosition) ? opposite : threatPosition;
    }
}
