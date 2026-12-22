using System.Collections.Generic;
using UnityEngine;

// The gold grid on the back wall, with wooden clothespins and fairy lights.
// Let go of a photo close to a free clothespin and it hangs there. Grab it to take it down or move it.
public class PhotoWall : MonoBehaviour
{
    static readonly List<PhotoWall> walls = new List<PhotoWall>();

    [Header("Clothespins")]
    public GameObject pinPrefab;
    public float[] columns = { -0.48f, -0.16f, 0.16f, 0.48f };
    [Tooltip("Height of the top edge of the photos (on the wires of the grid)")]
    public float[] rows = { 0.3825f, 0.1275f, -0.1275f, -0.3825f };
    public float distanceFromWall = 0.036f;

    [Header("Photos")]
    [Tooltip("How close to a clothespin the photo has to be (meters)")]
    public float reach = 0.22f;
    public float photoHalfHeight = 0.061f;
    public float maxTilt = 3f;

    readonly List<Transform> pins = new List<Transform>();
    Polaroid[] photos;

    void Awake()
    {
        for (int r = 0; r < rows.Length; r++)
        {
            for (int c = 0; c < columns.Length; c++)
            {
                GameObject pin = Instantiate(pinPrefab, transform);
                pin.transform.localPosition = new Vector3(columns[c], rows[r], distanceFromWall);
                pin.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-maxTilt, maxTilt));
                pins.Add(pin.transform);
            }
        }
        photos = new Polaroid[pins.Count];
    }

    void OnEnable() { walls.Add(this); }
    void OnDisable() { walls.Remove(this); }

    public int PhotoCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < photos.Length; i++) if (photos[i] != null) count++;
            return count;
        }
    }

    // Hangs the photo on the closest free clothespin, if there is one close enough.
    public static bool TryHang(Polaroid photo)
    {
        PhotoWall bestWall = null;
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int w = 0; w < walls.Count; w++)
        {
            PhotoWall wall = walls[w];
            for (int i = 0; i < wall.pins.Count; i++)
            {
                if (wall.photos[i] != null) continue;
                float distance = Vector3.Distance(photo.transform.position, wall.PhotoPosition(i));
                if (distance > wall.reach || distance >= bestDistance) continue;
                bestDistance = distance;
                bestWall = wall;
                best = i;
            }
        }
        if (bestWall == null) return false;

        bestWall.photos[best] = photo;
        photo.Wall = bestWall;
        photo.Hang(bestWall.PhotoPosition(best), bestWall.pins[best].rotation);
        return true;
    }

    // the middle of the photo that hangs on this clothespin
    Vector3 PhotoPosition(int index)
    {
        return pins[index].position - pins[index].up * photoHalfHeight;
    }

    public void Free(Polaroid photo)
    {
        for (int i = 0; i < photos.Length; i++)
        {
            if (photos[i] == photo) photos[i] = null;
        }
    }
}
