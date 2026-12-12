using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// The boot title is in its own scene; no map or gameplay objects load until the player starts.
public sealed class BlackoutTitleScreen : MonoBehaviour
{
    public const string GameScene = "Assets/Scenes/Fps.unity";
    public const string TitleScene = "Assets/Scenes/BlackoutTitle.unity";
    static bool startedFromTitle;
    bool loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetEntrance() { startedFromTitle = false; }

    public static bool ConsumeEntrance()
    {
        bool wasTitle = startedFromTitle;
        startedFromTitle = false;
        return wasTitle;
    }
    const string Art = "Blackout/TitleStudy/";
    RectTransform overlay, plane;
    Button startButton;
    Rect lastSafe;
    Vector2Int lastSize;

    void Awake()
    {
        BlackoutMusic.EnsurePlaying();   // the theme starts here and keeps playing into the match
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
        {
            var input = new GameObject("Title Input",typeof(EventSystem),typeof(StandaloneInputModule));
            input.transform.SetParent(transform,false);
        }
        var go = new GameObject("BLACKOUT Title",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
        go.transform.SetParent(transform,false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        overlay = (RectTransform)go.transform;
        var backdrop = Node(overlay,"Rooftop key art",Vector2.zero,Vector2.zero).gameObject.AddComponent<RawImage>();
        backdrop.texture = Resources.Load<Texture2D>(Art+"rooftop");
        backdrop.color = backdrop.texture == null ? new Color32(24,39,51,255) : Color.white;
        backdrop.raycastTarget = false;
        var cover = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        cover.aspectRatio = 16f/9f;
        cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        var hit = Node(overlay,"Tap anywhere",Vector2.zero,Vector2.zero);
        hit.anchorMin = Vector2.zero; hit.anchorMax = Vector2.one;
        hit.offsetMin = hit.offsetMax = Vector2.zero;
        var target = hit.gameObject.AddComponent<Image>();
        target.color = Color.clear;
        startButton = hit.gameObject.AddComponent<Button>();
        startButton.targetGraphic = target;
        startButton.transition = Selectable.Transition.None;
        startButton.onClick.AddListener(Enter);
        plane = Node(overlay,"Safe design plane",new Vector2(1600,900),Vector2.zero);
        var wordmark = Picture(plane,"Wordmark","wordmark",new Vector2(816,96),new Vector2(0,205));
        wordmark.raycastTarget = false;
        Paint(plane,"Start prompt plate",new Vector2(270,52),new Vector2(0,-359),new Color32(8,15,22,213));
        Paint(plane,"Amber accent",new Vector2(3,32),new Vector2(133.5f,-359),new Color32(226,148,82,255));
        var prompt = Picture(plane,"Tap to start label","prompt",Vector2.zero,new Vector2(0,-358.5f));
        if (prompt.texture != null) prompt.rectTransform.sizeDelta = new Vector2(prompt.texture.width,prompt.texture.height)*.5f;
        Fit();
    }
    void Enter()
    {
        if (loading) return;
        int index = SceneUtility.GetBuildIndexByScenePath(GameScene);
        if (index < 0)
        {
            // NO SCENE TO LOAD, SO DO NOT DEAD-END. Neither Fps.unity nor BlackoutTitle.unity exists in this
            // branch, so this method could never get past its own guard: the title showed and Start did
            // nothing. The game boots inside one scene and draws its menu from the St.Menu state, so the
            // title's job is to hand over to that state, not to load a file that is not there.
            Debug.Log("BLACKOUT: no game scene in the build settings; the title hands over to the menu state in place");
            startedFromTitle = true;
            gameObject.SetActive(false);
            return;
        }
        loading = true;
        startButton.interactable = false;
        startedFromTitle = true;
        var load = SceneManager.LoadSceneAsync(index,LoadSceneMode.Single);
        if (load == null)
        {
            startedFromTitle = false;
            loading = false;
            startButton.interactable = true;
        }
    }
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Enter();
        var size = new Vector2Int(Screen.width,Screen.height);
        var safe = Screen.safeArea;
        if (size != lastSize || safe != lastSafe) Fit();
    }
    void Fit()
    {
        lastSize = new Vector2Int(Screen.width,Screen.height);
        lastSafe = Screen.safeArea;
        var safe = lastSafe.width>0 && lastSafe.height>0 ? lastSafe : new Rect(0,0,Screen.width,Screen.height);
        float zoom = Mathf.Min(safe.width/1600f,safe.height/900f);
        plane.localScale = Vector3.one*zoom;
        plane.anchoredPosition = safe.center - new Vector2(Screen.width*.5f,Screen.height*.5f);
    }
    static RectTransform Node(RectTransform parent,string label,Vector2 size,Vector2 position)
    {
        var r = (RectTransform)new GameObject(label,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f,.5f);
        r.sizeDelta = size; r.anchoredPosition = position;
        return r;
    }
    static RawImage Picture(RectTransform parent,string label,string file,Vector2 size,Vector2 position)
    {
        var r=Node(parent,label,size,position).gameObject.AddComponent<RawImage>();
        r.texture=Resources.Load<Texture2D>(Art+file);
        r.raycastTarget=false;
        r.enabled=r.texture!=null;
        return r;
    }
    static void Paint(RectTransform parent,string label,Vector2 size,Vector2 position,Color color)
    {
        var i = Node(parent,label,size,position).gameObject.AddComponent<Image>();
        i.color=color; i.raycastTarget=false;
    }
}
