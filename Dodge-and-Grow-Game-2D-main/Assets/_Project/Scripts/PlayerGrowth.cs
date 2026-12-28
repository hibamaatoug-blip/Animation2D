using UnityEngine;

/// <summary>
/// Gere le grossissement du joueur lorsqu'il consomme de la nourriture.
/// </summary>
public class PlayerGrowth : MonoBehaviour
{
    private const float GrowthStep = 0.05f;
    private const float MaxScale = 2.0f;

    /// <summary>
    /// Augmente le localScale du joueur de 0.05 sur X et Y, avec un plafond a 2.
    /// </summary>
    public void Grow()
    {
        Vector3 currentScale = transform.localScale;
        float newX = Mathf.Min(currentScale.x + GrowthStep, MaxScale);
        float newY = Mathf.Min(currentScale.y + GrowthStep, MaxScale);
        transform.localScale = new Vector3(newX, newY, currentScale.z);
    }
}
