using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CreditsController : MonoBehaviour
{
    [System.Serializable]
    public class CreditEntry
    {
        public string roleTitle;          // Contoh: "Lead Programmer", "Game Designer", "2D Artist"
        public List<string> memberNames;  // Nama-nama orangnya
    }

    [Header("Credit Content")]
    [SerializeField] private string gameTitle = "YOUR GAME TITLE";
    [SerializeField] private List<CreditEntry> creditsList = new List<CreditEntry>();
    
    [TextArea(3, 6)]
    [SerializeField] private string thankYouMessage = "Thank you for playing!\nCreated with passion by our team.";

    [Header("UI References")]
    [SerializeField] private RectTransform scrollContent; 
    [SerializeField] private TextMeshProUGUI txtCredits; 
    [SerializeField] private Button btnMainMenu;        

    [Header("Scroll Settings")]
    [SerializeField] private float scrollSpeed = 50f;   
    [SerializeField] private float startDelay = 1f;     
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private bool isScrolling = false;

    private void Awake()
    {
        if (btnMainMenu != null)
            btnMainMenu.onClick.AddListener(ReturnToMainMenu);
    }

    private void Start()
    {
        if (txtCredits != null)
        {
            txtCredits.rectTransform.sizeDelta = new Vector2(1400f, 4000f);
            txtCredits.enableWordWrapping = false;
        }

        BuildCreditText();
        StartCoroutine(StartScrollRoutine());
    }

    private void Update()
    {
        if (!isScrolling || scrollContent == null) return;
        scrollContent.anchoredPosition += Vector2.up * (scrollSpeed * Time.deltaTime);
    }

    private IEnumerator StartScrollRoutine()
    {
        if (scrollContent != null)
        {
            scrollContent.anchoredPosition = new Vector2(0f, -Screen.height * 0.8f);
        }

        yield return new WaitForSeconds(startDelay);
        isScrolling = true;
    }

    /// <summary>
    /// Menyusun teks credits secara otomatis dari data Inspector
    /// </summary>
    private void BuildCreditText()
    {
        if (txtCredits == null) return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"<size=150%><b>{gameTitle}</b></size>\n\n");
        foreach (var entry in creditsList)
        {
            sb.AppendLine($"<color=#FFD700><b>{entry.roleTitle}</b></color>");

            if (entry.memberNames != null)
            {
                foreach (var name in entry.memberNames)
                {
                    sb.AppendLine(name);
                }
            }
            sb.AppendLine();
        }

        sb.AppendLine("\n\n");
        sb.AppendLine($"<size=120%><i>{thankYouMessage}</i></size>");

        txtCredits.text = sb.ToString();
    }

    public void ReturnToMainMenu()
    {
        SceneManager.LoadScene(mainMenuSceneName);
    }
}