using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// The game loop of Little Bloom Shop.
//
// DAY:   sign -> OPEN, a few orders, sunset, sign -> CLOSED, night, next day
// ORDER: bell rings, order appears in the notebook, touch the notebook to take it
//        (with the notepad: turn the page, then stamp the order TAKEN),
//        make the bouquet, put it on the main desk, press the desk bell,
//        the bouquet is scored, the board and the sun update, the next order comes.
// With the phone on the desk, the customer calls: pick up the receiver and the order
// is written in the notebook while the customer talks.
//
// All the text the player reads is in the shop (notebook, board, book): no pop-ups.
public class GameLoop : MonoBehaviour
{
    public enum State
    {
        Closed,           // waiting for the player to flip the sign to OPEN
        WaitingForOrder,  // the next customer is on the way
        OrderWaiting,     // the order is in the notebook, not taken yet
        Working,          // order taken, the player makes the bouquet
        DayOver,          // all orders done, waiting for the sign to be flipped to CLOSED
        PhoneRinging,     // a customer is calling, waiting for the player to pick up
        OnPhone           // the customer says the order, it is written in the notebook
    }

    [Header("Orders")]
    public List<OrderData> orders = new List<OrderData>();
    [Tooltip("Customers who call again another day, happy or sad")]
    public List<FollowUp> followUps = new List<FollowUp>();
    public int ordersPerDay = 3;
    public float delayBeforeOrder = 3f;    // seconds before the next customer
    public float resultTime = 6f;          // seconds the result stays in the notebook

    [Header("Shop parts")]
    public WrappingStation station;
    public TextMeshPro notebookText;
    public float notebookFontSize = 0.09f; // fixed size, so the text doesn't shrink when a hint shows up
    public Transform notebook;             // where the new-order sound plays
    public Bounds deliveryArea = new Bounds(Vector3.zero, Vector3.zero);   // box on the main desk where the bouquet is handed over (size 0 = anywhere)
    public ShopSign sign;
    public DayCycle dayCycle;
    public ScoreBoard scoreBoard;
    public FlowerStock flowerStock;
    public EncyclopediaPage encyclopedia;
    public TrashBin trashBin;
    [Tooltip("Optional: the notepad with the spiral (pages to turn, TAKEN stamp). Empty = the plain notebook text")]
    public Notepad notepad;
    [Tooltip("Optional: the customers call on this phone. Empty = the order just appears, with a bell")]
    public ShopPhone phone;

    [Header("Sounds (optional)")]
    public AudioClip newOrderSound;
    public AudioClip goodResultSound;
    public AudioClip badResultSound;
    public AudioClip unlockSound;

    [Header("State (read only)")]
    public State state = State.Closed;
    public int day = 0;
    public int ordersDoneToday = 0;

    OrderData currentOrder;
    public OrderData CurrentOrder { get { return currentOrder; } }   // read by the NextStepGuide
    bool[] usedOrders;
    readonly List<OrderData> callsAgain = new List<OrderData>();   // the stories that go on...
    readonly List<int> callsAgainDay = new List<int>();            // ...and the day of the call
    List<string> todayResults = new List<string>();
    string notebookPage = "";
    bool waitingForPageTurn;
    string workNote = "";
    NextStepGuide guide;

    // true while the notepad page with the last order has to be turned
    public bool WaitingForPageTurn { get { return waitingForPageTurn; } }

    // the text of the page in front, without the small notes
    public string NotebookPage { get { return notebookPage; } }

    void Start()
    {
        usedOrders = new bool[orders.Count];
        state = State.Closed;

        if (notebookText != null && notepad == null)
        {
            notebookText.enableAutoSizing = false;
            notebookText.fontSize = notebookFontSize;
        }

        if (sign != null) sign.SetOpen(false, true);
        if (dayCycle != null) dayCycle.SetNight(true);
        ShowPage(Title("Little Bloom Shop") + "\n\nTurn the sign on the door, so the street sees <b>OPEN</b>, to start day 1.");
    }

    // ================= called by the TouchButtons =================

    public void OnSignPressed()
    {
        if (state == State.Closed)
        {
            OpenShop();
        }
        else if (state == State.DayOver)
        {
            CloseShop();
        }
        else
        {
            ShowHint("Finish today's orders before closing the shop.");
        }
    }

    public void OnNotebookPressed()
    {
        if (waitingForPageTurn && notepad != null)
        {
            notepad.TurnPage();
            return;
        }

        if (state == State.OrderWaiting)
        {
            // with the stamp on the desk, the order is taken by stamping it
            if (notepad != null && notepad.HasStamp)
            {
                ShowHint("Pick up the stamp and stamp the order TAKEN.");
                return;
            }
            TakeOrder();
        }
    }

    // called by the notepad when the order on the page was stamped TAKEN
    public void OnOrderStamped()
    {
        if (state == State.OrderWaiting) TakeOrder();
    }

    void TakeOrder()
    {
        state = State.Working;
        workNote = NextNote();
        ShowPage(OrderPage(true));
    }

    // While the player works, the last line on the page always says what comes next.
    void Update()
    {
        if (state != State.Working) return;
        string note = NextNote();
        if (note == workNote) return;
        workNote = note;
        ShowPage(OrderPage(true));
    }

    string NextNote()
    {
        const string deliver = "Bring the finished bouquet to this desk and ring the bell.";
        if (guide == null) guide = FindFirstObjectByType<NextStepGuide>();
        if (guide == null || !guide.IsGuideOn) return deliver;

        switch (guide.StepNow())
        {
            case "paper": return "Now choose a wrapping paper from the wall behind you.";
            case "vase": return "Lay flowers on the paper. The book tells their meaning.";
            case "flap": return "Add more flowers, or fold the paper over them.";
            case "ribbon": return "Now tie it with a ribbon from the wall behind you.";
            default: return deliver;
        }
    }

    public void OnBellPressed()
    {
        if (state != State.Working)
        {
            if (state == State.OrderWaiting) ShowHint("Take the order in the notebook first.");
            if (state == State.PhoneRinging) ShowHint("The phone is ringing. Pick up the receiver.");
            return;
        }

        Bouquet bouquet = station.bouquet;
        if (!bouquet.isTied)
        {
            ShowHint("Wrap the bouquet and tie the ribbon first.");
            return;
        }
        if (station.bouquetGrab != null && station.bouquetGrab.isSelected)
        {
            ShowHint("Put the bouquet down on the desk, then ring the bell.");
            return;
        }
        if (!BouquetOnDesk(bouquet))
        {
            ShowHint("Bring the bouquet to this desk, next to the bell.");
            return;
        }

        Deliver(bouquet);
    }

    // Is the bouquet on the main desk? Its base point alone is not enough: lying on the desk,
    // the base can end up just under the bottom of the box (the box also counts the bell and the book).
    // So the whole wrapped cone is checked: it only has to touch the box.
    bool BouquetOnDesk(Bouquet bouquet)
    {
        if (deliveryArea.size == Vector3.zero) return true;
        if (deliveryArea.Contains(bouquet.transform.position)) return true;
        return station.wrapCone != null && deliveryArea.Intersects(station.wrapCone.bounds);
    }

    // ================= day =================

    void OpenShop()
    {
        day++;
        ordersDoneToday = 0;
        todayResults.Clear();

        if (sign != null) sign.SetOpen(true, false);
        if (dayCycle != null) dayCycle.SetDayProgress(0f);
        if (flowerStock != null) flowerStock.Restock();

        state = State.WaitingForOrder;
        ShowPage(Title("Day " + day) + "\n\nThe shop is open!\nWaiting for the first customer...");
        StartCoroutine(NextOrderAfter(delayBeforeOrder));
    }

    void EndDay()
    {
        state = State.DayOver;

        string page = Title("Day " + day + " is over!") + "\n\n";
        for (int i = 0; i < todayResults.Count; i++)
        {
            page += todayResults[i] + "\n";
        }
        if (scoreBoard != null) page += "\nShop score: " + scoreBoard.shopScore;
        page += "\n\nTurn the sign on the door, so the street sees <b>CLOSED</b>.";
        ShowPage(page);
    }

    void CloseShop()
    {
        state = State.Closed;

        if (sign != null) sign.SetOpen(false, false);
        if (dayCycle != null) dayCycle.SetNight(false);

        // tidy the shop for tomorrow
        if (trashBin != null) trashBin.CleanUpScraps();
        RemoveLoosePaperAndRibbons();
        if (station != null) station.ResetStation();
        if (flowerStock != null)
        {
            flowerStock.ClearLooseFlowers(station != null ? station.bouquet : null);
            flowerStock.Restock();
        }

        ShowPage(Title("Good night!") + "\n\nTurn the sign, so the street sees <b>OPEN</b>, to start day " + (day + 1) + ".");
    }

    void RemoveLoosePaperAndRibbons()
    {
        WrapItem[] items = FindObjectsByType<WrapItem>(FindObjectsSortMode.None);
        for (int i = 0; i < items.Length; i++)
        {
            Destroy(items[i].gameObject);
        }
    }

    // ================= orders =================

    IEnumerator NextOrderAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);

        currentOrder = PickOrder();
        if (currentOrder == null)
        {
            ShowPage("No orders found.\nAdd some in GameLoop > Orders.");
            yield break;
        }

        if (phone != null)
        {
            yield return PhoneCall();
            yield break;
        }

        if (newOrderSound != null)
        {
            Vector3 where = notebook != null ? notebook.position : transform.position;
            AudioSource.PlayClipAtPoint(newOrderSound, where);
        }

        // the notepad page with the last order is turned before the new order is written
        yield return WaitForCleanPage("A new customer! Turn the page.");

        state = State.OrderWaiting;
        ShowPage(OrderPage(false));
        if (notepad != null) notepad.MarkOrderOnPage();
    }

    // The phone rings until it is answered. Then the customer talks and the order is written at the same time.
    // Hanging up too early is fine: the rest of the order is written at once.
    IEnumerator PhoneCall()
    {
        while (phone.IsLifted) yield return null;   // the player still holds the receiver

        state = State.PhoneRinging;
        waitingForPageTurn = notepad != null && notepad.PageHasOrder;
        if (waitingForPageTurn) AddNote("The phone is ringing! Pick up the receiver.");
        else ShowPage(Title("Ring, ring!") + "\n\nThe phone is ringing. Pick up the receiver.");

        phone.StartRinging();
        while (!phone.IsLifted) yield return null;
        phone.StopRinging();

        // the page with the last order turns by itself if the player did not turn it
        if (waitingForPageTurn && notepad.PageHasOrder) notepad.TurnPage();
        waitingForPageTurn = false;

        state = State.OnPhone;
        ShowPage(OrderPage(false));
        TextMeshPro text = PageText;
        if (text != null)
        {
            text.maxVisibleCharacters = 0;
            text.ForceMeshUpdate();
        }
        yield return new WaitForSeconds(0.5f);

        AudioClip voice = OrderVoices.Load(currentOrder, "Order");
        if (voice != null && phone.IsLifted) phone.Talk(voice);

        // the writing follows the voice (a customer without a voice is written in 4 seconds)
        float time = 0f;
        while (phone.IsLifted && (voice != null ? phone.IsTalking : time < 4f))
        {
            time += Time.deltaTime;
            float progress = voice != null ? phone.TalkProgress : time / 4f;
            if (text != null) text.maxVisibleCharacters = Mathf.CeilToInt(text.textInfo.characterCount * progress);
            yield return null;
        }
        if (text != null) text.maxVisibleCharacters = 99999;

        state = State.OrderWaiting;
        if (notepad != null) notepad.MarkOrderOnPage();
    }

    IEnumerator WaitForCleanPage(string note)
    {
        if (notepad == null || !notepad.PageHasOrder) yield break;

        waitingForPageTurn = true;
        AddNote(note);
        while (notepad != null && notepad.PageHasOrder) yield return null;
        waitingForPageTurn = false;
    }

    // The next order not used yet whose flowers are already unlocked.
    // When every order was used, they can come again.
    OrderData PickOrder()
    {
        // someone from another day calls again (the first call of the day is always a new customer)
        for (int i = 0; i < callsAgain.Count && ordersDoneToday > 0; i++)
        {
            if (callsAgainDay[i] > day) continue;
            OrderData again = callsAgain[i];
            callsAgain.RemoveAt(i);
            callsAgainDay.RemoveAt(i);
            return again;
        }

        int unlocked = scoreBoard != null ? scoreBoard.unlockedCount : 0;

        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < orders.Count; i++)
            {
                if (!usedOrders[i] && orders[i].requiredUnlocks <= unlocked)
                {
                    usedOrders[i] = true;
                    return orders[i];
                }
            }
            // nothing left: allow repeats
            for (int i = 0; i < usedOrders.Length; i++) usedOrders[i] = false;
        }
        return null;
    }

    // The bouquet decides how the story of this customer goes on.
    void PlanFollowUp(OrderData order, int stars)
    {
        for (int i = 0; i < followUps.Count; i++)
        {
            FollowUp next = followUps[i];
            if (next.client != StoryName(order)) continue;
            callsAgain.Add(stars >= 2 ? next.ifHappy : next.ifSad);
            callsAgainDay.Add(day + Mathf.Max(1, next.daysLater));
        }
    }

    // A first order is known by its client, a later call by its voice folder.
    static string StoryName(OrderData order)
    {
        return string.IsNullOrEmpty(order.voiceFolder) ? order.clientName : order.voiceFolder;
    }

    string OrderPage(bool taken)
    {
        string page = OrderTop();

        if (taken)
        {
            // with the stamp, the TAKEN mark is on the paper
            if (notepad == null || !notepad.HasStamp) page += "<color=#B03060><b>[ TAKEN ]</b></color>\n";
            page += Small(workNote);
        }
        else if (notepad != null && notepad.HasStamp)
        {
            page += Small("Stamp this order TAKEN to start.");
        }
        else
        {
            page += "Touch the notebook to take this order.";
        }
        return page;
    }

    // order number, client and request
    string OrderTop()
    {
        string page = Small("Order " + (ordersDoneToday + 1) + " of " + ordersPerDay) + "\n";
        if (notepad == null) page += "\n";
        else page += "<size=55%> </size>\n";   // room for the tall letters of the client's name
        page += Title(currentOrder.clientName) + "\n";
        page += Quote(currentOrder.request) + "\n\n";
        return page;
    }

    void Deliver(Bouquet bouquet)
    {
        int total = BouquetEvaluator.CountFlowers(bouquet);
        int matches = BouquetEvaluator.CountMatches(bouquet, currentOrder);
        int stars = BouquetEvaluator.Stars(bouquet, currentOrder);

        string unlocked = "";
        if (scoreBoard != null) unlocked = scoreBoard.AddResult(stars);

        string reply = stars >= 2 ? currentOrder.happyReply : currentOrder.sadReply;
        string page;
        if (notepad == null)
        {
            todayResults.Add(currentOrder.clientName + "  " + BouquetEvaluator.StarText(stars));

            // the result stamp in the notebook
            page = "<b>" + currentOrder.clientName + "</b>  " + BouquetEvaluator.StarText(stars) + "\n\n";
            page += "<i>\"" + reply + "\"</i>\n\n";
            page += matches + " of " + total + " flowers matched the request.";
            if (unlocked != "") page += "\n\n<color=#2E7D32><b>New flower unlocked: " + unlocked + "!</b></color>";
        }
        else
        {
            todayResults.Add(currentOrder.clientName + "  " + Stars(stars));

            // the result is written under the order, so the page keeps the whole order
            page = OrderTop();
            page += Stars(stars) + "  " + Quote(reply) + "\n";
            page += Small(matches + " of " + total + " flowers matched the request.");
            if (unlocked != "") page += "\n<color=#2E7D32><b>New flower unlocked: " + unlocked + "!</b></color>";
        }
        PlanFollowUp(currentOrder, stars);
        ordersDoneToday++;
        ShowPage(page);

        AudioClip sound = stars >= 2 ? goodResultSound : badResultSound;
        if (sound != null) AudioSource.PlayClipAtPoint(sound, bouquet.transform.position);
        if (unlocked != "" && unlockSound != null) AudioSource.PlayClipAtPoint(unlockSound, bouquet.transform.position);

        // the customer takes the bouquet, the table is ready for the next one
        station.ResetStation();
        if (flowerStock != null) flowerStock.Restock();
        if (encyclopedia != null && unlocked != "") encyclopedia.Refresh();

        // the sun moves forward
        if (dayCycle != null) dayCycle.SetDayProgress((float)ordersDoneToday / ordersPerDay);

        // while the result is shown, nothing else can happen
        state = State.WaitingForOrder;
        if (ordersDoneToday >= ordersPerDay) StartCoroutine(EndDayAfter(resultTime));
        else StartCoroutine(NextOrderAfter(resultTime));
    }

    IEnumerator EndDayAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        yield return WaitForCleanPage("Turn the page to see how the day went.");
        EndDay();
    }

    // the delivery box is drawn in the Scene view when GameLoop is selected
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.7f, 0.8f);
        Gizmos.DrawWireCube(deliveryArea.center, deliveryArea.size);
    }

    // ================= notebook text =================

    // the text on the notepad page in front, or the plain notebook text
    TextMeshPro PageText
    {
        get
        {
            if (notepad != null && notepad.CurrentText != null) return notepad.CurrentText;
            return notebookText;
        }
    }

    void ShowPage(string page)
    {
        notebookPage = page;
        TextMeshPro text = PageText;
        if (text != null) text.text = page;
    }

    // A small note in place of the last line of the page (it goes away with the next page).
    // Replacing the line instead of adding one keeps the page the same length.
    void ShowHint(string hint)
    {
        TextMeshPro text = PageText;
        if (text == null) return;
        int lastLine = notebookPage.LastIndexOf('\n');
        string top = lastLine >= 0 ? notebookPage.Substring(0, lastLine + 1) : "";
        text.text = top + "<color=#777777><i>" + hint + "</i></color>";
    }

    // A small note under the page (the order on the page stays whole).
    void AddNote(string note)
    {
        TextMeshPro text = PageText;
        if (text == null) return;
        text.text = notebookPage + "\n<color=#777777><i>" + note + "</i></color>";
    }

    // ---------- text styles (the notepad has its own fonts, like the encyclopedia) ----------

    string Title(string text)
    {
        if (notepad == null) return "<b>" + text + "</b>";
        return "<font=\"" + Notepad.ScriptFont + "\"><size=165%><color=#3A5C44>" + text + "</color></size></font>";
    }

    string Quote(string text)
    {
        if (notepad == null) return "<i>\"" + text + "\"</i>";
        return "<font=\"" + Notepad.ItalicFont + "\">\u201C" + text + "\u201D</font>";
    }

    string Small(string text)
    {
        if (notepad == null) return text;
        return "<size=78%><color=#7A6A58>" + text + "</color></size>";
    }

    static string Stars(int stars)
    {
        string text = "<color=#C9962B>";
        for (int i = 0; i < 3; i++) text += i < stars ? "\u2605" : "\u2606";
        return text + "</color>";
    }
}
