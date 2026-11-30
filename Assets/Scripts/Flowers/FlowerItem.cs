using UnityEngine;

// Flower data.
public class FlowerItem : MonoBehaviour
{
    public string flowerName = "Rose";
    public string colorName = "Red";
    [TextArea] public string meaning = "";
    [Tooltip("Filler plants (baby's breath, eucalyptus, fern) don't count when the bouquet is scored")]
    public bool isFiller = false;
}