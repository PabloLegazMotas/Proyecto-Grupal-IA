using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public float maxHealth = 50f;
    public float health = 50f;

    [Header("UI Bar")]
    public bool showBar = true;
    public Vector2 barSize = new Vector2(60f, 6f);
    public Vector3 barWorldOffset = new Vector3(0f, 2f, 0f);
    public Color barBgColor = new Color(0f, 0f, 0f, 0.6f);
    public Color barFillColor = new Color(0.85f, 0.15f, 0.15f, 0.9f);
    public float barVisibleDistance = 25f;

    private Texture2D barBgTex;
    private Texture2D barFillTex;

    public void TakeDamage(float amount)
    {
        health -= amount;
        Debug.Log($"{gameObject.name} recibio {amount:0.0} de dano. Vida restante: {Mathf.Max(health, 0f):0.0}/{maxHealth:0.0}");
        if (health <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        Destroy(gameObject);
    }

    private void OnGUI()
    {
        if (!showBar)
            return;

        if (Camera.main == null)
            return;

        if (barBgTex == null || barFillTex == null)
            CreateTextures();

        Vector3 worldPos = transform.position + barWorldOffset;
        Vector3 screenPos = Camera.main.WorldToScreenPoint(worldPos);
        float distToCam = Vector3.Distance(Camera.main.transform.position, worldPos);
        if (screenPos.z < 0f)
            return;
        if (distToCam > barVisibleDistance)
            return;

        float clamped = Mathf.Clamp01(maxHealth <= 0f ? 0f : health / maxHealth);

        float w = barSize.x;
        float h = barSize.y;
        float x = screenPos.x - w * 0.5f;
        float y = Screen.height - screenPos.y;

        Rect bg = new Rect(x, y, w, h);
        GUI.DrawTexture(bg, barBgTex);
        if (clamped > 0f)
        {
            GUI.DrawTexture(new Rect(x, y, w * clamped, h), barFillTex);
        }
    }

    private void CreateTextures()
    {
        barBgTex = MakeTex(barBgColor);
        barFillTex = MakeTex(barFillColor);
    }

    private Texture2D MakeTex(Color c)
    {
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, c);
        tex.Apply();
        return tex;
    }
}
