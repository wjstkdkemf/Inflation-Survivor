using UnityEngine.Localization.Components;
using UnityEngine;

public class LoadFailureNotice : MonoBehaviour
{
    [SerializeField] private LocalizeStringEvent messageLabel;
    [SerializeField] private UnityEngine.Localization.Components.LocalizeStringEvent actionLabel;
    private System.Func<bool> retryAction;
    public void Show(string messageKey, System.Func<bool> onRetry = null)
    {
        messageLabel.StringReference.SetReference("MenuButton_Table", messageKey);
        retryAction = onRetry;
        actionLabel.StringReference.SetReference("MenuButton_Table",
            onRetry == null ? "Notice_Confirm" : "Notice_RetrySave");
    }

    public void OnActionClicked()
    {
        if (retryAction == null || retryAction())
            Close();
    }

    public void Close()
    {
        Destroy(gameObject);
    }
}
