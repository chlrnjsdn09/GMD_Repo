using System;
using System.Collections.Generic;

/// <summary>레벨을 바꾼 조작 하나. 이미 실행된 상태로 스택에 들어갑니다.</summary>
public interface IEditorCommand
{
    void Undo(EditorController editor);
    void Redo(EditorController editor);
}

/// <summary>
/// 설치/삭제/이동/회전 명령 기록. 최대 100개, 새 조작을 하면 다시 실행 목록은 비웁니다.
/// 파일에는 저장하지 않으므로 에디터를 나가면 사라집니다.
/// </summary>
public class UndoStack
{
    public const int MaxCount = 100;

    readonly LinkedList<IEditorCommand> undo = new LinkedList<IEditorCommand>();
    readonly Stack<IEditorCommand> redo = new Stack<IEditorCommand>();

    public event Action Changed;

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void Push(IEditorCommand command)
    {
        if (command == null) return;
        undo.AddLast(command);
        if (undo.Count > MaxCount) undo.RemoveFirst();
        redo.Clear();
        Changed?.Invoke();
    }

    public void Undo(EditorController editor)
    {
        if (!CanUndo) return;
        var command = undo.Last.Value;
        undo.RemoveLast();
        command.Undo(editor);
        redo.Push(command);
        Changed?.Invoke();
    }

    public void Redo(EditorController editor)
    {
        if (!CanRedo) return;
        var command = redo.Pop();
        command.Redo(editor);
        undo.AddLast(command);
        Changed?.Invoke();
    }
}

/// <summary>설치(isAdd) 또는 삭제. 끌어서 연속 설치, 같은 오브젝트 모두 삭제처럼 여러 개를 한 번에 묶습니다.</summary>
public class AddRemoveCommand : IEditorCommand
{
    readonly List<PlacedObject> objects;
    readonly bool isAdd;

    public AddRemoveCommand(List<PlacedObject> objects, bool isAdd)
    {
        this.objects = new List<PlacedObject>(objects);
        this.isAdd = isAdd;
    }

    public void Undo(EditorController editor) => Apply(editor, !isAdd);
    public void Redo(EditorController editor) => Apply(editor, isAdd);

    void Apply(EditorController editor, bool add)
    {
        foreach (var o in objects)
        {
            if (add) editor.AddObjectRaw(o);
            else editor.RemoveObjectRaw(o);
        }
    }
}

/// <summary>오브젝트 하나의 위치/각도/그룹 변경. 방향 버튼 누르고 있기, 끌어서 이동도 하나로 묶습니다.</summary>
public class TransformCommand : IEditorCommand
{
    public struct State
    {
        public int x, y, rot, group;
        public bool freeFly;

        public static State Of(PlacedObject o) => new State { x = o.x, y = o.y, rot = o.rot, group = o.group, freeFly = o.freeFly };
        public bool Equals(State other) => x == other.x && y == other.y && rot == other.rot && group == other.group && freeFly == other.freeFly;
    }

    readonly PlacedObject target;
    readonly State before;
    readonly State after;

    public TransformCommand(PlacedObject target, State before, State after)
    {
        this.target = target;
        this.before = before;
        this.after = after;
    }

    public void Undo(EditorController editor) => Apply(editor, before);
    public void Redo(EditorController editor) => Apply(editor, after);

    void Apply(EditorController editor, State s)
    {
        editor.SetTransformRaw(target, s.x, s.y, s.rot);
        editor.SetGroupRaw(target, s.group);
        editor.SetFreeFlyRaw(target, s.freeFly);
    }
}
