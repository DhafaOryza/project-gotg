using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menyimpan sisa stok shop selama satu hari.
/// Stok hanya di-reset ketika hari berganti, bukan setiap panel shop dibuka.
/// </summary>
public class ShopSessionData
{
    private readonly Dictionary<ItemDataSO, int> _stockByItem = new Dictionary<ItemDataSO, int>();
    private int _dayKey = int.MinValue;
    private bool _initialized;

    public int DayKey => _dayKey;
    public bool IsInitialized => _initialized;

    /// <summary>
    /// Mengisi stok untuk hari ini. Kalau hari belum berubah, stok yang sudah ada dipertahankan.
    /// Stok awal tiap item diambil dari <see cref="ItemDataSO.stack"/>.
    /// </summary>
    public void EnsureDay(int dayKey, IReadOnlyList<ItemDataSO> shopItems)
    {
        if (_initialized && _dayKey == dayKey) return;

        _dayKey = dayKey;
        _initialized = true;

        _stockByItem.Clear();
        if (shopItems == null) return;

        foreach (var item in shopItems)
        {
            if (item == null) continue;
            _stockByItem[item] = Mathf.Max(0, item.stack);
        }
    }

    public int GetStock(ItemDataSO item)
    {
        if (item == null) return 0;
        return _stockByItem.TryGetValue(item, out int stock) ? stock : 0;
    }

    /// <summary>Mengurangi stok shop. Return false kalau stok tidak cukup.</summary>
    public bool TryConsume(ItemDataSO item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;
        if (!_stockByItem.TryGetValue(item, out int stock) || stock < amount) return false;

        _stockByItem[item] = stock - amount;
        return true;
    }

    /// <summary>Menghapus semua stok supaya hari berikutnya diisi ulang dari awal.</summary>
    public void Reset()
    {
        _initialized = false;
        _dayKey = int.MinValue;
        _stockByItem.Clear();
    }
}
