using UnityEngine;
using UnityEngine.SceneManagement;

public class TitleMenu : MonoBehaviour
{
    [Tooltip("게임 시작 버튼을 누르면 이동할 씬 이름 (나중에 Town 씬이 완성되면 그걸로 바꾸세요)")]
    public string sceneToLoad = "TownScene";

    // 상세 패널 열면 숨기는 변수 
    [SerializeField] private GameObject categoryGroup;
    [SerializeField] private GameObject settingsHomeBottomButtons;

    [Header("메뉴 패널")]
    public GameObject mainMenuPanel;
    public GameObject continuePanel;
    public GameObject settingsPanel;

    [Header("설정 탭")]
    public GameObject keyboardPanel;
    public GameObject audioPanel;
    public GameObject videoPanel;

    void Start()
    {
        OpenMainMenu();
    }

    public void OpenMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (continuePanel != null) continuePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
    }

    public void OpenContinueMenu()
    {
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(false);
        try { SaveSlotWindow.OpenLoad(OpenMainMenu, null, "TitleProfileSelectionPanel"); }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            OpenMainMenu();
        }
    }

    public void OpenSettings()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (continuePanel != null) continuePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);

        OpenSettingsHome();
    }

    public void OpenSettingsHome()
    {
        categoryGroup.SetActive(true);
        settingsHomeBottomButtons.SetActive(true);

        keyboardPanel.SetActive(false);
        audioPanel.SetActive(false);
        videoPanel.SetActive(false);
    }

    public void OpenKeyboardSettings()
    {
        categoryGroup.SetActive(false);
        settingsHomeBottomButtons.SetActive(false);

        keyboardPanel.SetActive(true);
        audioPanel.SetActive(false);
        videoPanel.SetActive(false);
    }

    public void OpenAudioSettings()
    {
        categoryGroup.SetActive(false);
        settingsHomeBottomButtons.SetActive(false);

        keyboardPanel.SetActive(false);
        audioPanel.SetActive(true);
        videoPanel.SetActive(false);
    }

    public void OpenVideoSettings()
    {
        categoryGroup.SetActive(false);
        settingsHomeBottomButtons.SetActive(false);

        keyboardPanel.SetActive(false);
        audioPanel.SetActive(false);
        videoPanel.SetActive(true);
    }

    // Start 버튼의 OnClick()에 이 함수를 연결하세요
    public void OnStartGame()
    {
        SaveLoadRequest.Clear();
        // 불러오기와 같은 창(ContinuePanel)을 쓰고 메인 메뉴는 숨김.
        // 메인 메뉴를 켜 둔 채로 열면, 불러오기를 한 번 연 뒤에는 창이 메인 메뉴 뒤에 깔려 눌리지 않았음
        mainMenuPanel.SetActive(false);
        settingsPanel.SetActive(false);
        try { SaveSlotWindow.OpenNewGame(StartNewGame, OpenMainMenu, null, "TitleProfileSelectionPanel"); }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            OpenMainMenu();
        }
    }

    private void StartNewGame(int profileSlot)
    {
        SaveGameService.BeginNewGame(profileSlot);
        SceneManager.LoadScene(sceneToLoad);
    }

    // 게임 종료 버튼의 OnClick()에 이 함수를 연결하세요
    public void OnQuitGame()
    {
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
