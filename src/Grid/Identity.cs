using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DynamicFormationGrid
{
    // A native coordinate index stays reserved when a character leaves the party.
    internal sealed class Book
    {
        readonly List<string> ids=new List<string>();
        readonly Dictionary<string,int> indices=new Dictionary<string,int>(StringComparer.Ordinal);
        internal int Count => ids.Count;

        internal int Bind(string id)
        {
            if(string.IsNullOrEmpty(id)) throw new InvalidDataException("Missing formation identity");
            if(indices.TryGetValue(id,out int slot)) return slot;
            indices.Add(id,ids.Count);
            ids.Add(id);
            return ids.Count-1;
        }

        // Maintain the v1 wire format for existing saves and rollback to 0.4.0.
        internal string Encode()
        {
            using(var bytes=new MemoryStream())
            using(var writer=new BinaryWriter(bytes,Encoding.UTF8))
            {
                writer.Write((byte)1);
                writer.Write(ids.Count);
                foreach(string id in ids)
                {
                    writer.Write(id);
                    writer.Write((byte)0);
                    writer.Write(string.Empty);
                    writer.Write(0f);
                    writer.Write(0f);
                }
                writer.Flush();
                return Convert.ToBase64String(bytes.ToArray());
            }
        }

        internal static Book Decode(string value)
        {
            var book=new Book();
            using(var bytes=new MemoryStream(Convert.FromBase64String(value)))
            using(var reader=new BinaryReader(bytes,Encoding.UTF8))
            {
                if(reader.ReadByte()!=1) throw new InvalidDataException("Unknown formation data");
                int n=reader.ReadInt32();
                if(n<0 || n>bytes.Length/11) throw new InvalidDataException("Invalid formation count");
                for(int i=0;i<n;i++)
                {
                    if(book.Bind(reader.ReadString())!=i) throw new InvalidDataException("Duplicate formation identity");
                    // Skip retired mode, owner and offsets without compacting slots.
                    if(reader.ReadByte()>2) throw new InvalidDataException("Invalid legacy record");
                    reader.ReadString();
                    reader.ReadSingle();
                    reader.ReadSingle();
                }
                if(bytes.Position!=bytes.Length) throw new InvalidDataException("Unexpected formation data");
            }
            return book;
        }
    }

    internal sealed class Roster
    {
        internal readonly int[] slot;
        internal readonly Vector2[] world;
        internal readonly Dictionary<string,int> active=new Dictionary<string,int>(StringComparer.Ordinal);
        internal Roster(Book data,string[] ids)
        {
            slot=new int[ids.Length];
            world=new Vector2[ids.Length];
            for(int i=0;i<ids.Length;i++)
            {
                active.Add(ids[i],i);
                slot[i]=data.Bind(ids[i]);
            }
        }
        internal void Resolve(Vector2[] raw,float scale)
        {
            for(int i=0;i<world.Length;i++) world[i]=raw[slot[i]]*scale;
        }
    }
}
