using System;
using System.Collections.Generic;
using ReputationInterfaceRemake;
using UnityEngine;
using Api = ReputationInterfaceRemake.ReputationBoardApi;

namespace ReputationPageExample;

public sealed class ExampleMod : IMod
{
    private const string Id = "cirno9.reputation_page_example";
    private const int Count = 1;
    private readonly List<string> pages = new List<string>();
    private readonly ReputationElement[] sample = new ReputationElement[1];
    private GameObject host;
    private ModLog log;

    public void Init(ModManifest manifest) => log = new ModLog(manifest);

    public void OnEnable()
    {
        if (pages.Count > 0) return;
        try
        {
            for (int i = 1; i <= Count; i++)
            {
                int number = i;
                string key = Id + ".page." + number;
                string label = number.ToString("D2");
                var options = new ReputationTabOptions(Id, () => "示例 " + label)
                {
                    Order = number,
                    ModName = () => "Reputation Page Example",
                    Tooltip = () => $"第 {number} 页，共 {Count} 页"
                };
                if (Api.RegisterPage(key, options, ui => Show(ui, number, label),
                    rowTooltip: _ => "仅展示模拟声望，不写入存档"))
                {
                    pages.Add(key);
                }
                else
                {
                    log.Error("示例页注册失败，键已占用：" + key);
                }
            }
            log.Log($"已注册 {pages.Count} 个示例页。");
        }
        catch (Exception ex)
        {
            log.Error("注册示例页失败：" + ex);
            OnDisable();
            throw;
        }
    }

    private IEnumerable<ReputationElement> Show(ReputationUIManager ui, int number, string label)
    {
        if (host == null)
        {
            host = new GameObject("ReputationPageExample_Rows");
            host.SetActive(false);
            host.transform.SetParent(ui.uiPanel.transform, false);
        }
        if (sample[0] == null)
        {
            sample[0] = UnityEngine.Object.Instantiate(ui.reputationPrefab, host.transform, false)
                .GetComponent<ReputationElement>();
        }
        var row = sample[0];
        int value = (number * 20 + 200) % 400 - 200;
        row.reputationTitle.text = "示例势力 " + label;
        row.reputationStatus.text = "模拟声望";
        row.reputationNumber.text = value.ToString();
        row.UpdateBar(value);
        return sample;
    }

    public void OnDisable()
    {
        foreach (string key in pages) Api.UnregisterPage(key);
        pages.Clear();
        if (host != null) UnityEngine.Object.Destroy(host);
        host = null;
        sample[0] = null;
    }
}
