using System.Collections.Generic;
using UnityEngine;


[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class EndGoalHandler : MonoBehaviour
{
    [SerializeField] string destinationScene = "Title";
    [SerializeField] GameObject lockedVisual;
    [SerializeField] GameObject unlockedVisual;

    readonly HashSet<CoinHandler> remaining = new HashSet<CoinHandler>();
    BoxCollider exitTrigger;
    bool leaving;

    public int RemainingCoins => remaining.Count;
    public bool IsUnlocked { get; private set; }

    void Awake()
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        exitTrigger = GetComponent<BoxCollider>();
        exitTrigger.isTrigger = true;
        SetUnlocked(false);
    }

    void Start()
    {
        foreach (CoinHandler coin in FindObjectsByType<CoinHandler>(FindObjectsSortMode.None))
        {
            if (coin.gameObject.scene != gameObject.scene || !coin.isActiveAndEnabled || coin.IsCollected)
            {
                continue;
            }

            remaining.Add(coin);
            coin.Collected += OnCollected;
        }

        if (remaining.Count == 0)
        {
            SetUnlocked(true);
        }
    }

    void OnCollected(CoinHandler coin)
    {
        coin.Collected -= OnCollected;

        if (remaining.Remove(coin) && remaining.Count == 0)
        {
            SetUnlocked(true);
        }
    }

    void SetUnlocked(bool unlocked)
    {
        IsUnlocked = unlocked;
        exitTrigger.enabled = unlocked;

        if (lockedVisual && lockedVisual != gameObject)
        {
            lockedVisual.SetActive(!unlocked);
        }

        if (unlockedVisual && unlockedVisual != gameObject)
        {
            unlockedVisual.SetActive(unlocked);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsUnlocked || leaving || !isActiveAndEnabled)
        {
            return;
        }

        CharacterHandler player = other.GetComponentInParent<CharacterHandler>();

        if (!player || player.IsDead)
        {
            return;
        }

        leaving = SceneHandler.LoadScene(destinationScene);
    }

    void OnDestroy()
    {
        foreach (CoinHandler coin in remaining)
        {
            if (coin)
            {
                coin.Collected -= OnCollected;
            }
        }
    }
}
