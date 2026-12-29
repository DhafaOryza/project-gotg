using UnityEngine.EventSystems;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Linq;

public class ShopUI : MonoBehaviour
{
    // [SerializeField] private GameObject _shopMainPanel;

    // [Header("UI Controls")]
    // [SerializeField] private Button _exitButton;

    // [Header("Shop List")]
    // [SerializeField] private Transform _contentContainer;
    // [SerializeField] private ItemCardUI _cardPrefab;
    // private const int MaxCards = 8;

    // [Header("Currency")]
    // [SerializeField] private TextMeshProUGUI _txtCurrency;
    
    // [Header("Detail")]
    // [SerializeField] private ItemDetailUI _detailUI;

    // [Header("Navigation")]
    // [SerializeField] private Selectable firstSelectedButton;
    // [SerializeField] private Selectable _fallbackSelectable; 

    // public Selectable FirstSelectedButton => firstSelectedButton;

    // private CurrencyManager _currencyManager;
    // private ItemManager _itemManager;
    // private ItemCardUI _selectedCard;

    // private readonly List<ItemCardUI> _cards = new List<ItemCardUI>();
    // private readonly List<GameObject> _emptySlots = new List<GameObject>();
    // private ShopSessionData _shopSession;

    // private void Awake()
    // {
    //     if (_exitButton != null)
    //         _exitButton.onClick.AddListener(CloseUI);

    //     if (_detailUI != null)
    //         _detailUI.OnBuyClicked += HandleBuyClicked;
    // }

    // private void OnDestroy()
    // {
    //     if (_exitButton != null)
    //         _exitButton.onClick.RemoveListener(CloseUI);

    //     if (_detailUI != null)
    //         _detailUI.OnBuyClicked -= HandleBuyClicked;
    // }

    // private void OnEnable()
    // {
    //     Initialize();
    // }

    // private void OnDisable()
    // {
    //     UnsubscribeManagers();
    //     ClearCards();
    // }

    // public void Initialize()
    // {
    //     UnsubscribeManagers();

    //     GameManager gameManager = GameManager.Instance;
    //     _currencyManager = gameManager != null ? gameManager.currencyManager : null;
    //     _itemManager = gameManager != null ? gameManager.itemManager : null;

    //     if (_currencyManager != null)
    //         _currencyManager.OnChange += HandleCurrencyChanged;

    //     if (_itemManager != null)
    //         _itemManager.OnChosenItemsChanged += RefreshDetail;

    //     if (_shopMainPanel != null)
    //         _shopMainPanel.SetActive(true);

    //     RefreshCurrency();
    //     BuildCards();

    //     Selectable targetInitial = firstSelectedButton;

    //     if (targetInitial == null && _cards.Count > 0)
    //     {
    //         targetInitial = _cards[0].GetComponent<Selectable>();
    //     }

    //     if (targetInitial == null)
    //     {
    //         targetInitial = _fallbackSelectable != null ? _fallbackSelectable : _exitButton;
    //     }

    //     PlayerUI.Instance?.SetSelectedObject(targetInitial);
    // }

    // private void HandleCurrencyChanged()
    // {
    //     RefreshCurrency();
    //     RefreshDetail();
    // }

    // public void CloseUI()
    // {
    //     if (_shopMainPanel != null)
    //         _shopMainPanel.SetActive(false);

    //     gameObject.SetActive(false);

    //     EventSystem.current?.SetSelectedGameObject(null);
    //     PlayerUI.Instance?.CloseAllRolePanels();
    // }

    // #region Cards

    // private void BuildCards()
    // {
    //     // Clear first, otherwise the cards are duplicated every time the shop opens.
    //     ClearCards();
    //     if (_contentContainer == null) return;

    //     GameSessionData sessionData = GameSessionData.GetOrCreate();
    //     List<ItemDataSO> shopItems = sessionData != null && sessionData.items != null
    //         ? sessionData.items
    //         : new List<ItemDataSO>();

    //     _shopSession = sessionData != null ? sessionData.ShopSession : null;

    //     // Stock only refills when the day changes, not every time the shop opens.
    //     _shopSession?.EnsureDay(GetCurrentDayKey(), shopItems);

    //     int generatedCount = 0;

    //     if (_cardPrefab != null)
    //     {
    //         foreach (var item in shopItems)
    //         {
    //             if (item == null) continue;
    //             if (generatedCount >= MaxCards) break;

    //             int initialStock = _shopSession != null ? _shopSession.GetStock(item) : Mathf.Max(0, item.stack);

    //             ItemCardUI card = Instantiate(_cardPrefab, _contentContainer);
    //             card.InitializeShop(item, initialStock);
    //             card.OnSelected += HandleCardSelected;
    //             _cards.Add(card);
    //             generatedCount++;
    //         }
    //     }

    //     while (generatedCount < MaxCards)
    //     {
    //         GameObject emptySlot = new GameObject("None", typeof(RectTransform));
    //         emptySlot.transform.SetParent(_contentContainer, false);
    //         _emptySlots.Add(emptySlot);
    //         generatedCount++;
    //     }

    //     if (_cards.Count > 0)
    //     {            
    //         HandleCardSelected(_cards[0]);
    //     }
    //     else
    //     {
    //         RefreshDetail();
    //     }
    // }

    // private void ClearCards()
    // {
    //     foreach (var card in _cards)
    //     {
    //         if (card == null) continue;

    //         card.OnSelected -= HandleCardSelected;
    //     }

    //     if (_contentContainer != null)
    //     {
    //         for (int i = _contentContainer.childCount - 1; i >= 0; i--)
    //             Destroy(_contentContainer.GetChild(i).gameObject);
    //     }

    //     _cards.Clear();
    //     _emptySlots.Clear();
    //     _selectedCard = null;

    //     if (_detailUI != null)
    //         _detailUI.Clear();
    // }

    // private void HandleCardSelected()
    // {
    //     // _selectedCard = selected;

    //     RefreshDetail();
    // }

    // #endregion

    // #region Detail & Buy

    // private void RefreshDetail()
    // {
    //     if (_detailUI == null) return;

    //     if (_selectedCard == null || _selectedCard.Data == null)
    //     {
    //         _detailUI.Clear();
    //         return;
    //     }

    //     ItemDataSO item = _selectedCard.Data;
    //     bool canAfford = _currencyManager != null && _currencyManager.Money >= item.price;
    //     int shopStock = _shopSession != null ? _shopSession.GetStock(item) : 0;
    //     bool isAvailable = shopStock > 0 && _itemManager != null && _itemManager.CanAddItem(item);

    //     _detailUI.Show(item, canAfford, isAvailable);
        
    //     Debug.Log($"[ShopUI] money={(_currencyManager != null ? _currencyManager.Money : -1)}, price={item.price}, stock={shopStock}, canAfford={canAfford}, isAvailable={isAvailable}, hasManager={_itemManager != null}");
    // }

    // /// <summary>
    // /// Pays for the selected item and puts it in a free slot. The money is refunded if adding fails.
    // /// </summary>
    // private void HandleBuyClicked()
    // {
    //     if (_selectedCard == null || _selectedCard.Data == null) return;
    //     if (_currencyManager == null || _itemManager == null) return;

    //     ItemDataSO item = _selectedCard.Data;

    //     if (_shopSession == null || _shopSession.GetStock(item) <= 0) return;

    //     if (!_itemManager.CanAddItem(item))
    //     {
    //         RefreshDetail();
    //         return;
    //     }

    //     int price = item.price;
    //     if (!_currencyManager.SpendMoney(price))
    //     {
    //         RefreshDetail();
    //         return;
    //     }

    //     // One purchase adds 1 stock to the inventory, not a full stack.
    //     if (!_itemManager.TryAddItem(item, 1))
    //     {
    //         _currencyManager.AddMoney(price);
    //         return;
    //     }

    //     _shopSession.TryConsume(item, 1);
    //     int currentStock = _shopSession.GetStock(item);

    //     var card = _cards.FirstOrDefault(c => c.Data == item);
    //     if (card != null)
    //     {
    //         card.UpdateStock(currentStock);
    //     }


    //     RefreshDetail();

    //     bool isBuyButtonDisabled = _detailUI != null && 
    //                                _detailUI.BuyButton != null && 
    //                                !_detailUI.BuyButton.interactable;

    //     if (isBuyButtonDisabled)
    //     {
    //         if (PlayerUI.Instance != null && _detailUI.BuyButton != null)
    //         {
    //             Selectable fallbackTarget = (_selectedCard != null) 
    //                 ? _selectedCard.GetComponent<Selectable>() 
    //                 : _fallbackSelectable;

    //             PlayerUI.Instance.RedirectFocus(_detailUI.BuyButton, fallbackTarget);
    //         }
    //         else
    //         {
    //             ShiftFocusToFallback();
    //         }
    //     }
    // }

    // private void UnsubscribeManagers()
    // {
    //     if (_currencyManager != null)
    //         _currencyManager.OnChange -= HandleCurrencyChanged;

    //     if (_itemManager != null)
    //         _itemManager.OnChosenItemsChanged -= RefreshDetail;
    // }

    // private void RefreshCurrency()
    // {
    //     if (_txtCurrency == null || _currencyManager == null) return;

    //     _txtCurrency.text = $"{_currencyManager.Money}";
    // }

    // private static int GetCurrentDayKey()
    // {
    //     GameManager gameManager = GameManager.Instance;
    //     return gameManager != null && gameManager.nightController != null
    //         ? gameManager.nightController.CurrentNightIndex
    //         : 0;
    // }

    // /// <summary>
    // /// Memindahkan fokus kursor secara aman ke kartu yang sedang aktif, fallback, atau tombol Exit.
    // /// </summary>
    // public void ShiftFocusToFallback()
    // {

    //     Selectable target = _selectedCard != null ? _selectedCard.GetComponent<Selectable>() : null;

    //     if (target == null || !target.isActiveAndEnabled || !target.IsInteractable())
    //     {
    //         target = _fallbackSelectable;
    //     }

    //     if (target == null || !target.isActiveAndEnabled || !target.IsInteractable())
    //     {
    //         target = _exitButton;
    //     }

    //     if (target != null)
    //     {
    //         PlayerUI.Instance?.SetSelectedObject(target);
    //     }
    // }

    // #endregion
}