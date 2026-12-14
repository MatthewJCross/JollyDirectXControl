using System;
using System.Collections.Generic;

namespace Jolly2DEngine.Controls.JollyHexEditor
{
    public sealed class BinaryDocument
    {
        private readonly List<byte> bytes;
        private readonly Stack<Edit> undo = new();
        private readonly Stack<Edit> redo = new();
        private sealed record Edit(int Offset, byte[] Before, byte[] After);
        public event EventHandler? Changed;
        public int Length => bytes.Count;
        public byte this[int index] => bytes[index];

        public BinaryDocument(byte[] data)
        {
            bytes = new List<byte>(data);
        }

        public byte[] ToArray() => bytes.ToArray();

        public byte[] Read(int offset, int count) => bytes.GetRange(offset, count).ToArray();

        public void Replace(int offset, int count, byte[] data)
        {
            byte[] before = Read(offset, count);
            byte[] after = (byte[])data.Clone();
            Apply(offset, count, after);
            undo.Push(new Edit(offset, before, after));
            redo.Clear();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Apply(int offset, int count, byte[] data)
        {
            bytes.RemoveRange(offset, count);
            bytes.InsertRange(offset, data);
        }

        public void Undo()
        {
            if (!undo.TryPop(out Edit? edit)) return;
            Apply(edit.Offset, edit.After.Length, edit.Before);
            redo.Push(edit);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Redo()
        {
            if (!redo.TryPop(out Edit? edit)) return;
            Apply(edit.Offset, edit.Before.Length, edit.After);
            undo.Push(edit);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
