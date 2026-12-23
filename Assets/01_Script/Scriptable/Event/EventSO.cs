using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "newEventSO", menuName = "EventSO/Event")]
public class EventSO : ScriptableObject 
{
    [Header("Event Information")]
    [SerializeField] private string _eventId;
    [SerializeField] private string _eventName;

    [Header("Spawn Settings")]
    [Tooltip("Durasi event (detik). Event berhenti setelah waktu ini habis, terlepas dari durasi wave.")]
    [Min(0.1f)] public float eventDuration = 30f;

    [Tooltip("Interval spawn (detik) untuk musuh special/event ini. Berjalan independen dari interval spawn wave biasa.")]
    [Min(0.1f)] public float spawnInterval = 5f;

    [Header("Enemy List")]
    [Tooltip("Daftar Pool ID musuh yang bisa di-spawn oleh event ini.")]
    public List<PoolIdSO> enemyIds = new List<PoolIdSO>();

    public string EventId => _eventId;
    public string EventName => _eventName;
}