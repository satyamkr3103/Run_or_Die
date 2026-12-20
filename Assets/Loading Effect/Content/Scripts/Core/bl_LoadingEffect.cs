using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class bl_LoadingEffect : MonoBehaviour {

    [Header("Settings")]
    [SerializeField]public int ID;
    [SerializeField]private bool Loading = false;
    public float FadeSpeed = 4;
    [Header("References")]
    [SerializeField]private LoadingUIInfo[] LoadingUI;

    [HideInInspector]public bool ShowList = true;
    private CanvasGroup m_CanvasGroup;

    
    
    
    void Awake()
    {
        
        if (GetComponent<CanvasGroup>() != null)
        {
            m_CanvasGroup = GetComponent<CanvasGroup>();
        }
        else
        {
            m_CanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
        
        m_CanvasGroup.alpha = (Loading) ? 1 : 0;
    }

    
    
    
    void Start()
    {
        
        for (int i = 0; i < LoadingUI.Length; i++)
        {
            LoadingUI[i].Init();
        }
    }

    
    
    
    void Update()
    {
        if (LoadingUI == null || LoadingUI.Length <= 0)
            return;

        if (Loading)
        {
            OnLoading();
        }
        else
        {
            OnUnLoading();
        }
    }

    
    
    
    void OnLoading()
    {
        for (int i = 0; i < LoadingUI.Length; i++)
        {
            if (LoadingUI[i].UI != null)
            {
                
                if (LoadingUI[i].NextDelay > Time.time)
                {
                    return;
                }
                
                if (LoadingUI[i].m_Type == LoadingEffectType.Rotate)
                {
                    
                    LoadingUI[i].UI.Rotate(((LoadingUI[i].Axis * (LoadingUI[i].Speed * 10)) * Time.deltaTime), Space.World);
                }
                else if (LoadingUI[i].m_Type == LoadingEffectType.Filled)
                {
                    
                    if (LoadingUI[i].PingPong)
                    {
                        if (LoadingUI[i].Forward)
                        {
                            LoadingUI[i].Value += Time.deltaTime * (LoadingUI[i].Speed / 10);
                            LoadingUI[i].Image.fillAmount = LoadingUI[i].Curve.Evaluate(LoadingUI[i].Value);
                            if (LoadingUI[i].Image.fillAmount >= 1)
                            {
                                LoadingUI[i].Forward = !LoadingUI[i].Forward;
                            }
                        }
                        else
                        {
                            LoadingUI[i].Value -= Time.deltaTime * (LoadingUI[i].Speed / 10);
                            LoadingUI[i].Image.fillAmount = LoadingUI[i].Curve.Evaluate(LoadingUI[i].Value);
                            if (LoadingUI[i].Image.fillAmount <= 0)
                            {
                                LoadingUI[i].Forward = !LoadingUI[i].Forward;
                            }
                        }
                    }
                    else 
                    {
                        if (LoadingUI[i].Forward)
                        {
                            LoadingUI[i].Value += Time.deltaTime * (LoadingUI[i].Speed / 10);
                            LoadingUI[i].Image.fillAmount = LoadingUI[i].Curve.Evaluate(LoadingUI[i].Value);
                            if (LoadingUI[i].Image.fillAmount >= 1)
                            {
                                LoadingUI[i].Forward = !LoadingUI[i].Forward;
                                LoadingUI[i].Image.fillClockwise = !LoadingUI[i].Image.fillClockwise;
                                if (LoadingUI[i].Image.fillMethod == Image.FillMethod.Horizontal || LoadingUI[i].Image.fillMethod == Image.FillMethod.Vertical)
                                {
                                    if (LoadingUI[i].Image.fillOrigin == (int)Image.OriginHorizontal.Left) { LoadingUI[i].Image.fillOrigin = (int)Image.OriginHorizontal.Right; }
                                    else
                                    {
                                        LoadingUI[i].Image.fillOrigin = (int)Image.OriginHorizontal.Left;
                                    }
                                }
                            }
                        }
                        else
                        {
                            LoadingUI[i].Value -= Time.deltaTime * (LoadingUI[i].Speed / 10);
                            LoadingUI[i].Image.fillAmount = LoadingUI[i].Curve.Evaluate(LoadingUI[i].Value);
                            if (LoadingUI[i].Image.fillAmount <= 0)
                            {
                                LoadingUI[i].Forward = !LoadingUI[i].Forward;
                                LoadingUI[i].Image.fillClockwise = !LoadingUI[i].Image.fillClockwise;
                                if (LoadingUI[i].Image.fillMethod == Image.FillMethod.Horizontal || LoadingUI[i].Image.fillMethod == Image.FillMethod.Vertical)
                                {
                                    if (LoadingUI[i].Image.fillOrigin == (int)Image.OriginHorizontal.Left) { LoadingUI[i].Image.fillOrigin = (int)Image.OriginHorizontal.Right; }
                                    else
                                    {
                                        LoadingUI[i].Image.fillOrigin = (int)Image.OriginHorizontal.Left;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        
        if (m_CanvasGroup.alpha < 1)
        {
            m_CanvasGroup.alpha = Mathf.Lerp(m_CanvasGroup.alpha, 1, Time.deltaTime * FadeSpeed);
        }
    }

    
    
    
    void OnUnLoading()
    {
        
        if (m_CanvasGroup.alpha > 0)
        {
            m_CanvasGroup.alpha = Mathf.Lerp(m_CanvasGroup.alpha, 0, Time.deltaTime * FadeSpeed);
        }
    }

    
    
    
    public bool isLoading
    {
        get
        {
            return Loading;
        }
        set
        {
            Loading = value;
        }
    }
}