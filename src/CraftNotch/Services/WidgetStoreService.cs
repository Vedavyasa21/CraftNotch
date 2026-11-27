using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>Persists the small island widgets that hold user content: to-dos and the sticky note.</summary>
public class WidgetStoreService
{
    private readonly string _filePath;
    private string _note = "";
    private bool _loading;

    public ObservableCollection<TodoItem> Todos { get; } = new();

    public string Note
    {
        get => _note;
        set
        {
            if (_note == value) return;
            _note = value;
            if (!_loading) Save();
        }
    }

    public WidgetStoreService()
    {
        _filePath = Path.Combine(SettingsService.DataFolder, "widgets.json");
        Load();
    }

    public int OpenTodoCount => Todos.Count(t => !t.IsDone);

    public void AddTodo(string text)
    {
        text = text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        Todos.Insert(0, new TodoItem { Text = text });
        Save();
    }

    public void RemoveTodo(TodoItem item)
    {
        Todos.Remove(item);
        Save();
    }

    public void ClearDone()
    {
        foreach (var done in Todos.Where(t => t.IsDone).ToList()) Todos.Remove(done);
        Save();
    }

    public void ToggleTodo(TodoItem item)
    {
        item.IsDone = !item.IsDone;
        Save();
    }

    public void SaveNow() => Save();

    public sealed class Store
    {
        public string Note { get; set; } = "";
        public ObservableCollection<TodoItem> Todos { get; set; } = new();
    }

    private void Load()
    {
        _loading = true;
        try
        {
            if (File.Exists(_filePath))
            {
                var store = JsonSerializer.Deserialize<Store>(File.ReadAllText(_filePath));
                if (store != null)
                {
                    _note = store.Note ?? "";
                    Todos.Clear();
                    foreach (var todo in store.Todos) Todos.Add(todo);
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WidgetStoreService] load: {ex.Message}");
        }
        finally
        {
            _loading = false;
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsService.DataFolder);
            var store = new Store { Note = _note, Todos = Todos };
            File.WriteAllText(_filePath, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WidgetStoreService] save: {ex.Message}");
        }
    }
}
