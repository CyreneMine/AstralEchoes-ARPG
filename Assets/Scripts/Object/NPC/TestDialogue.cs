using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class TestDialogue : MonoBehaviour
{
    private InteractPanel interactPanel;
    // private bool canOverlap = true;
    private NpcData npcData;
    [SerializeField] private int npcId; 
    [SerializeField] private int currenMissionId;
    [SerializeField]private BoxCollider boxCollider;
    private Collider currentCollider;
    void Start()
    {
        if (boxCollider == null)
        {
            boxCollider = gameObject.AddComponent<BoxCollider>();
            boxCollider.isTrigger = true;
            boxCollider.size = new Vector3(3f, 2f, 3f);
        }
        //预热面板 避免卡顿
        UIManager.Instance.ShowPanel<InteractPanel>();
        UIManager.Instance.HidePanel<InteractPanel>();
        npcData = ConfigMgr.Instance.GetNpcConfig(npcId);
    }
    public void ReCheckTrigger()
    {
        if (currentCollider != null)
            UIManager.Instance.ShowPanel<InteractPanel>().SetOwner(gameObject);
    }

    private void OnEnable()
    {
        DialogueMgr.Instance.onDialogueEnd += ReCheckTrigger;
    }

    private void OnDisable()
    {
        DialogueMgr.Instance.onDialogueEnd -= ReCheckTrigger;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")||other.gameObject.layer != LayerMask.NameToLayer("Player"))
            return;
        currentCollider = other;
        UIManager.Instance.ShowPanel<InteractPanel>().SetOwner(gameObject);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")||other.gameObject.layer != LayerMask.NameToLayer("Player")||other != currentCollider)
            return;
        UIManager.Instance.HidePanel<InteractPanel>();
        currentCollider = null;
    }
    private void OnDestroy()
    {
        if (currentCollider != null)
            UIManager.Instance.HidePanel<InteractPanel>(false);
    }
    public void StartDialogue()
    {
        UIManager.Instance.ShowPanel<DialoguePanel>();
        //暂时写死 0号任务
        string path = $"Npc/{npcId}/Mission_{npcData.missionIds[currenMissionId]}_Accept";
        DialogueMgr.Instance.StartDialogue(path,npcData.missionIds[currenMissionId],npcId);
    }

}
