using System;
using System.Collections.Generic;

namespace KnowledgeIsland
{
    // JSON contracts shared with Server/ProgressApi (ProgressModel.cs) and Server/Recognizer.
    // Field names must match the server exactly (JsonUtility uses field names).

    [Serializable]
    public sealed class ProgressSnapshot
    {
        public int[] stars = new int[SaveData.Stages];
        public int[] bestScore = new int[SaveData.Stages];
        public int[] checkpoints = new int[SaveData.Stages];
        public long correct;
        public long wrong;
        public long drawings;
        public List<string> creatures = new List<string>();
        public List<string> badges = new List<string>();
        public int unlockedStages;
        // Shop economy (server v1). Sent snapshot: only equippedSkin (and only after a change on this device);
        // gold, items, outfits and rewards travel as ops. Received state: the server totals.
        public int economy;
        public long gold;
        public long goldEarned;
        public List<ItemStack> items = new List<ItemStack>();
        public List<string> skins = new List<string>();
        public string equippedSkin;
        public List<string> claimed = new List<string>();
    }

    [Serializable]
    public sealed class CounterOp
    {
        public string id;
        public string key;
        public int delta;
        public string item;   // shop ops: item id or "skin:<id>"; gold ops: reward id ("first:..." = once)
        public int cost;      // buy ops: total gold
    }

    [Serializable]
    public sealed class SyncRequest
    {
        public string deviceId;
        public ProgressSnapshot snapshot;
        public List<CounterOp> ops = new List<CounterOp>();
    }

    [Serializable]
    public sealed class SyncResponse
    {
        public ProgressSnapshot state;
        public long revision;
        public List<string> acknowledged = new List<string>();
        public int duplicates;
        public List<string> rejected = new List<string>();
        public string serverTime;
    }

    [Serializable]
    public sealed class ItemStack
    {
        public string id;
        public int count;
    }

    [Serializable]
    public sealed class AuthRequest
    {
        public string username;
        public string password;
        public string displayName;
    }

    [Serializable]
    public sealed class AuthResponse
    {
        public string token;
        public string username;
        public string displayName;
        public string expires;
    }

    [Serializable]
    public sealed class ErrorResponse
    {
        public string error;
        public string message;
    }

    [Serializable]
    public sealed class StrokeDto
    {
        public float[] x;
        public float[] y;
    }

    [Serializable]
    public sealed class RecognizeRequest
    {
        public float canvasSize;
        public List<StrokeDto> strokes = new List<StrokeDto>();
    }

    [Serializable]
    public sealed class TopGuess
    {
        public string label;
        public string labelVi;
        public float p;
    }

    [Serializable]
    public sealed class RecognizeResponse
    {
        public string status;     // ok | uncertain | empty | too_small | too_complex
        public string label;
        public string labelVi;
        public int creature = -1; // museum index, -1 = none
        public float confidence;
        public float threshold;
        public bool accepted;
        public string message;
        public List<TopGuess> top = new List<TopGuess>();
        public int millis;
    }

    [Serializable]
    internal sealed class PendingOps
    {
        public List<CounterOp> ops = new List<CounterOp>();
    }

    [Serializable]
    internal sealed class StringList
    {
        public List<string> items = new List<string>();
    }
}
