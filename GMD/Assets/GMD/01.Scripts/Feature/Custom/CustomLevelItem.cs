using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>레벨 목록의 항목 하나: 이름, 오브젝트 수, 마지막 수정 시각.</summary>
public class CustomLevelItem : MonoBehaviour
{
    public Button button;
    public TMP_Text nameText;
    public TMP_Text infoText;

    public void Bind(CustomLevel level, Action onClick)
    {
        if (nameText) nameText.text = level.name;
        if (infoText)
        {
            var updated = level.UpdatedAtUtc;
            string time = updated == DateTime.MinValue ? "-" : updated.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            infoText.text = $"{level.objects.Count} objects  ·  {time}";
        }
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => onClick());
    }
}
