using UnityEngine;

[RequireComponent(typeof(MaterialController))]
public sealed class PulsePlatform : MonoBehaviour
{
    MaterialController controller;

    void Awake() => controller = GetComponent<MaterialController>();

    void Update()
    {
        float phase = (1f + Mathf.Sin(Time.time * 2f)) * 0.5f;
        controller.SetColor("_Tint", Color.Lerp(Color.blue, Color.magenta, phase));
    }
}

