using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zarzadza zebranymi notatkami zerwanymi ze scian i udostepnia je zakladce Notebook w ekwipunku.
/// </summary>
public class NotebookManager : MonoBehaviour
{
    [Serializable]
    public class CollectedNoteData
    {
        public string id;
        public string title;
        public string content;
        public RoomTag sourceRoomTag;
    }

    private readonly List<CollectedNoteData> collectedNotes = new List<CollectedNoteData>();
    private readonly List<WallNote> worldNotes = new List<WallNote>();

    public IReadOnlyList<CollectedNoteData> CollectedNotes => collectedNotes;
    public int CollectedCount => collectedNotes.Count;

    public event Action<CollectedNoteData> OnNoteCollected;
    public event Action OnNotesReset;

    public void RegisterWorldNote(WallNote note)
    {
        if (note != null && !worldNotes.Contains(note))
        {
            worldNotes.Add(note);
        }
    }

    public void CollectNote(WallNote note)
    {
        if (note == null) return;

        string id = note.GetResolvedId();
        for (int i = 0; i < collectedNotes.Count; i++)
        {
            if (collectedNotes[i].id == id) return;
        }

        CollectedNoteData data = new CollectedNoteData
        {
            id = id,
            title = string.IsNullOrEmpty(note.noteTitle) ? "Untitled Note" : note.noteTitle,
            content = string.IsNullOrEmpty(note.noteContent) ? "" : note.noteContent,
            sourceRoomTag = note.sourceRoomTag
        };

        collectedNotes.Add(data);
        Debug.Log($"[NotebookManager] Zebrano notatke: {data.title} (lacznie: {collectedNotes.Count})");
        OnNoteCollected?.Invoke(data);
    }

    public void ResetNotes()
    {
        collectedNotes.Clear();
        worldNotes.Clear();
        OnNotesReset?.Invoke();
    }
}
