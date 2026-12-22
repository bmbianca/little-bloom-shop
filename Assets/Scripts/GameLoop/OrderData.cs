using UnityEngine;

// One customer order, filled in the Inspector (GameLoop > Orders).
// Good flowers are written as "Name/Color", for example "Rose/Red".
// Write only the name ("Tulip") if any color is fine.
[System.Serializable]
public class OrderData
{
    public string clientName = "Ana";
    [TextArea(2, 5)] public string request = "It's my parents' anniversary tomorrow...";
    public string[] goodFlowers = new string[] { "Rose/Red" };
    [Tooltip("How many flowers must be unlocked before this order can appear (0 = from the start)")]
    public int requiredUnlocks = 0;
    [TextArea(1, 3)] public string happyReply = "It's perfect, thank you!";
    [TextArea(1, 3)] public string sadReply = "Hmm... not quite what I meant.";
    [Tooltip("Folder in Resources/Voices/Orders. Empty = the client's name")]
    public string voiceFolder = "";
}

// A customer who calls again another day. What they say depends on the bouquet they got.
[System.Serializable]
public class FollowUp
{
    [Tooltip("The client name of the first order, or the voice folder of a later one (VladGood) for a third call")]
    public string client = "Ana";
    public int daysLater = 1;
    [Tooltip("After 2 or 3 stars")]
    public OrderData ifHappy;
    [Tooltip("After 1 star")]
    public OrderData ifSad;
}
