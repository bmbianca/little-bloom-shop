using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// The little round sweeper that lives in the corner, next to the broom.
// Tap the flower on its back: it drives around the shop, takes the mess off the floor and goes home.
// Tap it again while it works and it goes home right away.
// It finds its way with a small NavMesh of the shop floor, made each time it starts.
public class FloorSweeper : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("The part that drives around (the dock stays)")]
    public Transform body;
    public Transform[] brushes;
    public AudioSource motor;

    [Header("Driving")]
    public float speed = 0.55f;
    public float turnSpeed = 260f;
    public float radius = 0.16f;
    [Tooltip("It takes things from this far")]
    public float reach = 0.2f;
    [Tooltip("Things it cannot get next to (behind a bucket, under a stand) are still pulled in from this far")]
    public float longReach = 0.8f;

    enum Mode { Resting, Cleaning, GoingHome }

    Mode mode = Mode.Resting;
    public bool IsWorking { get { return mode != Mode.Resting; } }
    Vector3 homePosition;
    Quaternion homeRotation;
    NavMeshDataInstance floorMap;
    NavMeshPath path;
    readonly List<Vector3> corners = new List<Vector3>();
    readonly List<Rigidbody> tooFar = new List<Rigidbody>();
    float motorVolume;

    float FloorHeight { get { return transform.position.y; } }
    Vector3 InFrontOfDock { get { return homePosition + homeRotation * Vector3.forward * 0.4f; } }

    void Awake()
    {
        homePosition = body.position;
        homeRotation = body.rotation;
        path = new NavMeshPath();
        if (motor != null)
        {
            motorVolume = motor.volume;
            motor.volume = 0f;
        }
    }

    void OnDestroy()
    {
        floorMap.Remove();
    }

    // called by the TouchButton (the flower)
    public void OnFlowerPressed()
    {
        if (mode == Mode.Cleaning)
        {
            mode = Mode.GoingHome;
            return;
        }
        if (mode == Mode.GoingHome) return;

        tooFar.Clear();
        if (NearestMess() == null)
        {
            Feedback.Play("sweeper_nothing", body.position);
            return;
        }
        mode = Mode.Cleaning;
        StartCoroutine(Clean());
    }

    void Update()
    {
        bool running = mode != Mode.Resting;

        if (running)
        {
            for (int i = 0; i < brushes.Length; i++)
            {
                brushes[i].Rotate(0f, (i % 2 == 0 ? 1f : -1f) * 540f * Time.deltaTime, 0f, Space.Self);
            }
        }

        if (motor == null) return;
        motor.volume = Mathf.MoveTowards(motor.volume, running ? motorVolume : 0f, Time.deltaTime * motorVolume * 3f);
        if (running && !motor.isPlaying) motor.Play();
        else if (!running && motor.isPlaying && motor.volume <= 0.001f) motor.Stop();
    }

    // ================= cleaning =================

    IEnumerator Clean()
    {
        Feedback.Play("sweeper_start", body.position);
        MakeFloorMap();
        yield return DriveStraight(InFrontOfDock);

        while (mode == Mode.Cleaning)
        {
            Rigidbody item = NearestMess();
            if (item == null) break;

            yield return DriveTo(item);
            if (mode != Mode.Cleaning) break;
            if (!FloorMess.IsMess(item)) continue;   // the player took it

            if (FlatDistance(item.worldCenterOfMass, body.position) <= longReach) yield return Swallow(item);
            else tooFar.Add(item);
        }

        mode = Mode.GoingHome;
        yield return DriveHome();
        Feedback.Play("sweeper_done", body.position);
        mode = Mode.Resting;
    }

    Rigidbody NearestMess()
    {
        Rigidbody nearest = null;
        float best = float.MaxValue;
        List<Rigidbody> mess = FloorMess.FindOnFloor(FloorHeight);
        for (int i = 0; i < mess.Count; i++)
        {
            if (tooFar.Contains(mess[i])) continue;
            float distance = FlatDistance(mess[i].worldCenterOfMass, body.position);
            if (distance < best)
            {
                best = distance;
                nearest = mess[i];
            }
        }
        return nearest;
    }

    IEnumerator Swallow(Rigidbody item)
    {
        Transform piece = FloorMess.PickUp(item);
        Feedback.Play("sweeper_suck", body.position);
        yield return FloorMess.MoveInto(piece, body, Vector3.up * 0.03f, 0.1f, 0.25f);
        if (piece != null) Destroy(piece.gameObject);
    }

    // ================= driving =================

    IEnumerator DriveTo(Rigidbody item)
    {
        float giveUp = Time.time + 20f;
        float nextPath = 0f;
        while (mode == Mode.Cleaning && FloorMess.IsMess(item) && Time.time < giveUp)
        {
            if (FlatDistance(item.worldCenterOfMass, body.position) <= reach) yield break;

            // the piece can move (the player sweeps too), so the way is checked again and again
            if (Time.time >= nextPath)
            {
                nextPath = Time.time + 0.5f;
                FindWay(item.worldCenterOfMass);
            }
            if (!DriveAlongWay()) yield break;
            yield return null;
        }
    }

    IEnumerator DriveHome()
    {
        float giveUp = Time.time + 30f;
        FindWay(InFrontOfDock);
        while (Time.time < giveUp && DriveAlongWay()) yield return null;
        yield return DriveStraight(InFrontOfDock);

        // turns its face to the shop and backs into the dock
        while (Quaternion.Angle(body.rotation, homeRotation) > 0.5f)
        {
            body.rotation = Quaternion.RotateTowards(body.rotation, homeRotation, turnSpeed * Time.deltaTime);
            yield return null;
        }
        while (Vector3.Distance(body.position, homePosition) > 0.001f)
        {
            body.position = Vector3.MoveTowards(body.position, homePosition, speed * 0.5f * Time.deltaTime);
            yield return null;
        }
        body.SetPositionAndRotation(homePosition, homeRotation);
    }

    IEnumerator DriveStraight(Vector3 target)
    {
        corners.Clear();
        corners.Add(target);
        while (DriveAlongWay()) yield return null;
    }

    // One step along the way. False = it has arrived.
    bool DriveAlongWay()
    {
        while (corners.Count > 0 && FlatDistance(corners[0], body.position) < 0.02f) corners.RemoveAt(0);
        if (corners.Count == 0) return false;

        Vector3 to = corners[0] - body.position;
        to.y = 0f;
        Quaternion look = Quaternion.LookRotation(to);
        body.rotation = Quaternion.RotateTowards(body.rotation, look, turnSpeed * Time.deltaTime);

        // it turns on the spot first, then drives
        if (Quaternion.Angle(body.rotation, look) < 20f)
        {
            body.position = Vector3.MoveTowards(body.position, body.position + to, speed * Time.deltaTime);
        }
        return true;
    }

    // Fills corners with the way around the furniture to the closest free spot near the target.
    void FindWay(Vector3 target)
    {
        corners.Clear();
        target.y = FloorHeight;

        NavMeshHit start;
        if (!NavMesh.SamplePosition(body.position, out start, 0.5f, NavMesh.AllAreas)) return;

        for (float around = 0f; around <= longReach; around += 0.2f)
        {
            int directions = around == 0f ? 1 : 12;
            float shortest = float.MaxValue;
            for (int i = 0; i < directions; i++)
            {
                Vector3 spot = target + Quaternion.Euler(0f, i * 360f / directions, 0f) * Vector3.forward * around;
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(spot, out hit, 0.12f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;

                Vector3[] way = path.corners;
                float length = 0f;
                for (int c = 1; c < way.Length; c++) length += Vector3.Distance(way[c - 1], way[c]);
                if (length >= shortest) continue;

                shortest = length;
                corners.Clear();
                for (int c = 1; c < way.Length; c++) corners.Add(way[c]);
            }
            if (shortest < float.MaxValue) return;
        }
    }

    // The free floor of the shop as it is now. Loose things on the floor are not obstacles.
    void MakeFloorMap()
    {
        floorMap.Remove();

        Bounds area = new Bounds(transform.position + Vector3.up * 0.3f, new Vector3(16f, 1f, 16f));
        List<NavMeshBuildMarkup> ignored = new List<NavMeshBuildMarkup>
        {
            new NavMeshBuildMarkup { root = transform, ignoreFromBuild = true }
        };
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(area, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, ignored, sources);
        sources.RemoveAll(IsLoose);

        NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = radius;
        settings.agentHeight = 0.12f;
        settings.agentClimb = 0.04f;
        settings.agentSlope = 20f;
        settings.minRegionArea = 1f;      // no map inside the hollow desks
        settings.overrideVoxelSize = true;
        settings.voxelSize = 0.04f;

        NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
        if (data != null) floorMap = NavMesh.AddNavMeshData(data);
    }

    static bool IsLoose(NavMeshBuildSource source)
    {
        Collider part = source.component as Collider;
        if (part == null || part.attachedRigidbody == null) return false;
        return part.GetComponentInParent<TrashBin>() == null;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return Vector3.Distance(a, b);
    }
}
