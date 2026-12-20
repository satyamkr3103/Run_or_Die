using UnityEngine;

public class bl_LEExampleUsage : MonoBehaviour {

    public int ID;

    
    
    
	public void Show()
    {
        bl_LoadingUtils.GetLoading(ID).isLoading = true;
    }

    
    
    
    public void Hide()
    {
        bl_LoadingUtils.GetLoading(ID).isLoading = false;
    }
}