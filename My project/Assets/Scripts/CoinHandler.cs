using System;
using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public class CoinHandler : MonoBehaviour
{
    public event Action<CoinHandler> Collected;
    public bool IsCollected { get; private set; }

    void Reset()
    {
        GetComponent<SphereCollider>().isTrigger = true;
    }

    public void Collect()
    {
        if (IsCollected || !isActiveAndEnabled)
        {
            return;
        }

        IsCollected = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
        Collected?.Invoke(this);
    }
}
