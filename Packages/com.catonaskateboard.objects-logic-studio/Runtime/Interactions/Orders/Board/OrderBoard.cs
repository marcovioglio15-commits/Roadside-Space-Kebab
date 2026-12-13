using System;
using CatOnASkateboard.AudioStudio;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Selects how the board picks a free row for a ticket.</summary>
    public enum OrderBoardMode { Queue, MatchingOrders }

    /// <summary>Shows waiting orders in the board's scene slots.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Order Board")]
    public sealed class OrderBoard : MonoBehaviour
    {
        #region Fields

        [Header("Scene Board")]
        [Tooltip("ID selected in Available Orders. Use a different ID for each active board.")]
        [SerializeField]
        private string identity = "Orders";
        [Tooltip("One 3D or world-space Canvas TextMeshPro object per slot.")]
        [SerializeField]
        private TMP_Text[] slots = Array.Empty<TMP_Text>();
        [Tooltip("Extra text rows to prepare per slot. Count the variant text, plus any base text with a custom style or a semicolon. Each semicolon starts another row.")]
        [SerializeField]
        [Range(1, 33)]
        private int paragraphCapacity = 9;

        [Header("Display Mode")]
        [Tooltip("Queue uses the next free slot. Matching Orders uses the catalog names below.")]
        [SerializeField]
        private OrderBoardMode mode;
        [Tooltip("One catalog name per slot. A base name also accepts its variants and combos.")]
        [SerializeField]
        private string[] orderNames = Array.Empty<string>();
        [Header("Slot Objects")]
        [Tooltip("Show each assigned scene object only while its text slot has an order.")]
        [SerializeField]
        private bool showSlotObjects;
        [Tooltip("Play sfx_neworder when this customer's first slot object appears.")]
        [SerializeField]
        private bool newOrderSound = true;
        [Tooltip("Optional scene object for each text slot, in the same order as the slots above.")]
        [SerializeField]
        private GameObject[] slotObjects = Array.Empty<GameObject>();
        [Tooltip("Reveal occupied slot objects and their text in sequence. The first slot appears immediately.")]
        [SerializeField]
        private bool staggerSlotObjects;
        [Tooltip("Game seconds between reveals. Each slot can override this delay.")]
        [SerializeField]
        [Range(0f, 10f)]
        private float slotObjectDelay = 0.25f;
        [Tooltip("Set a different reveal delay for any slot. List entries follow the text slots.")]
        [SerializeField]
        private OrderSlotRevealDelay[] slotObjectDelays = Array.Empty<OrderSlotRevealDelay>();
        [Tooltip("Tint the slot object based on how the delivery went.")]
        [SerializeField]
        private bool tintByState;
        [Tooltip("Tint while the order is waiting.")]
        [SerializeField]
        private Color pendingTint = new Color(0.78f, 0.60f, 0.43f, 1f);
        [Tooltip("Tint after a correct delivery.")]
        [SerializeField]
        private Color completedTint = new Color(0.46f, 0.88f, 0.49f, 1f);
        [Tooltip("Tint for a waiting order after a wrong delivery.")]
        [SerializeField]
        private Color incorrectTint = new Color(1f, 0.39f, 0.35f, 1f);

        private OrderSlotObject[] objectViews = Array.Empty<OrderSlotObject>();
        private OrderBoardText[] formatting = Array.Empty<OrderBoardText>();
        private OrderTicket[] occupied = Array.Empty<OrderTicket>();
        private FontStyles[] styles = Array.Empty<FontStyles>();
        private string[] originals = Array.Empty<string>();
        private bool registered;
        private int generation = -1;
        private readonly OrderBoardReveal reveal = new OrderBoardReveal();

        #endregion
        #region Properties

        /// <summary>Board ID used by orders and the queue.</summary>
        public string Identity => identity;
        /// <summary>Number of order slots.</summary>
        public int Capacity => slots.Length;
        /// <summary>Number of extra text rows the editor prepares per slot.</summary>
        public int ParagraphCapacity => paragraphCapacity;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Registers a valid board and immediately fills available slots from waiting orders.</summary>
        private void OnEnable()
        {
            // Edit Mode keeps the scene's sample text and objects visible.
            if (!Application.isPlaying)
                return;
            Initialize();
        }

        /// <summary>Saves the scene setup and registers the board before it receives tickets.</summary>
        internal void Initialize()
        {
            // A new Play session can reuse this component with scene reload disabled.
            if (generation != OrderQueue.Generation)
            {
                registered = false;
                Restore();
                generation = OrderQueue.Generation;
            }
            if (registered)
                return;
            if (!TryValidate(out string warning))
            {
                Debug.LogWarning(warning, this);
                return;
            }
            occupied = new OrderTicket[slots.Length];
            styles = new FontStyles[slots.Length];
            originals = new string[slots.Length];
            objectViews = showSlotObjects ? new OrderSlotObject[slots.Length] : Array.Empty<OrderSlotObject>();
            formatting = new OrderBoardText[slots.Length];
            reveal.Initialize(this, slots.Length);
            // Prepare each scene slot before the queue can assign an order to it.
            for (int index = 0; index < slots.Length; index++)
            {
                formatting[index] = slots[index].GetComponent<OrderBoardText>();
                formatting[index]?.Initialize(slots[index]);
                styles[index] = slots[index].fontStyle;
                originals[index] = slots[index].text;
                if (index < objectViews.Length && index < slotObjects.Length && slotObjects[index] != null)
                    objectViews[index] = new OrderSlotObject(slotObjects[index], tintByState);
                slots[index].text = string.Empty;
            }
            registered = OrderQueue.Add(this);
            if (!registered)
                Restore();
        }

        /// <summary>Returns occupied tickets to the queue when their board disappears.</summary>
        private void OnDisable()
        {
            // Waiting tickets can move to another board with the same ID.
            if (registered)
                OrderQueue.Remove(this);
            registered = false;
            Restore();
        }

        /// <summary>Restores the scene text, slot objects and colors when the board stops.</summary>
        private void Restore()
        {
            // Cancel delayed draws before restoring the scene objects.
            reveal.Clear();
            foreach (OrderBoardText text in formatting)
                if (text != null)
                    text.Restore();
            formatting = Array.Empty<OrderBoardText>();
            foreach (OrderSlotObject view in objectViews)
                view?.Restore();
            objectViews = Array.Empty<OrderSlotObject>();
            for (int index = 0; index < originals.Length; index++)
                if (index < slots.Length && slots[index] != null)
                {
                    slots[index].text = originals[index];
                    slots[index].fontStyle = styles[index];
                }
            occupied = Array.Empty<OrderTicket>();
            originals = Array.Empty<string>();
        }

        #endregion
        #region Slots

        /// <summary>Reserves a free slot and draws the ticket when its reveal starts.</summary>
        /// <param name="ticket">Order waiting for this board.</param>
        /// <returns>True if the ticket received a slot, even if it is still hidden.</returns>
        internal bool TryAssign(OrderTicket ticket)
        {
            // Prefer a variant or combo's exact slot before using a base-order slot.
            int index = mode == OrderBoardMode.Queue ? FindSlot(null) : FindSlot(ticket.Name);
            if (index < 0 && mode == OrderBoardMode.MatchingOrders && ticket.Name != ticket.Entry.Name)
                index = FindSlot(ticket.Entry.Name);
            if (index < 0)
                return false;
            occupied[index] = ticket;
            ticket.Board = this;
            ticket.Slot = index;
            if (!showSlotObjects || !staggerSlotObjects || reveal.Schedule(ticket, RevealDelay(index)))
            {
                Draw(ticket);
                if (ticket.Board == this && ticket.Owner != null)
                    ticket.Owner.NotifyDisplayed();
            }
            return true;
        }

        /// <summary>Gets the delay to use before showing this slot.</summary>
        /// <param name="index">Assigned slot in text-slot order.</param>
        /// <returns>The per-slot override or shared board interval.</returns>
        private float RevealDelay(int index)
        {
            return slotObjectDelays != null && index < slotObjectDelays.Length && slotObjectDelays[index] is { Override: true }
                ? slotObjectDelays[index].Delay : slotObjectDelay;
        }

        /// <summary>Finds the first free row that accepts the given name.</summary>
        /// <param name="order">Catalog name. Pass null to accept any row.</param>
        /// <returns>Index of the first compatible free slot, or minus one.</returns>
        private int FindSlot(string order)
        {
            for (int index = 0; index < occupied.Length; index++)
                if (occupied[index] == null && slots[index] != null && (order == null || orderNames[index] == order))
                    return index;
            return -1;
        }

        /// <summary>Shows the ticket text, slot object and delivery color.</summary>
        /// <param name="ticket">Ticket assigned to the slot being drawn.</param>
        internal void Draw(OrderTicket ticket)
        {
            if (!OwnsSlot(ticket) || reveal.IsPending(ticket.Slot))
                return;
            int index = ticket.Slot;
            // Only the first new visible slot object can play the arrival sound.
            if (index < objectViews.Length && objectViews[index] != null && objectViews[index].Show(Tint(ticket))
                && newOrderSound && ticket.Owner.TryAnnounceOrder())
                StudioAudio.Play("sfx_neworder", transform);
            slots[index].text = OrderTextParagraphs.PlainText(ticket.Candidate.MainText);
            slots[index].fontStyle = styles[index];
            // A day step can pick a different catalog for this customer.
            OrderTextStyle shared = ticket.Owner.ActiveCatalog?.TextStyle;
            if (formatting[index] == null && (ticket.Candidate.HasVariants || ticket.Candidate.MainText.IndexOf(';') >= 0
                || OrderTextStyle.Resolve(ticket.Entry.TextStyle, shared) != null))
                Debug.LogWarning("Prepare text paragraphs on this Order Board before Play for ';' separators, recipe variants or custom typography.", this);
            else
                formatting[index]?.Draw(ticket.Candidate, shared);
        }

        /// <summary>Refreshes the slot color after a delivery.</summary>
        /// <param name="ticket">Ticket whose completion or incorrect state may have changed.</param>
        internal void RefreshFeedback(OrderTicket ticket)
        {
            if (OwnsSlot(ticket) && ticket.Slot < objectViews.Length)
                objectViews[ticket.Slot]?.ApplyTint(Tint(ticket));
        }

        /// <summary>Checks that this board still holds the ticket and its text slot exists.</summary>
        /// <param name="ticket">Ticket to display.</param>
        /// <returns>True when this board still displays the exact ticket.</returns>
        private bool OwnsSlot(OrderTicket ticket)
        {
            return ticket.Slot >= 0 && ticket.Slot < occupied.Length && occupied[ticket.Slot] == ticket && slots[ticket.Slot] != null;
        }

        /// <summary>Picks the slot color for the current delivery state.</summary>
        /// <param name="ticket">Current order ticket.</param>
        /// <returns>Completed, incorrect or pending tint.</returns>
        private Color Tint(OrderTicket ticket)
        {
            return ticket.Completed ? completedTint : ticket.Incorrect ? incorrectTint : pendingTint;
        }

        /// <summary>Clears a departed customer's slot without shifting other visible orders.</summary>
        /// <param name="ticket">Ticket released by its owner.</param>
        internal void Release(OrderTicket ticket)
        {
            int index = ticket.Slot;
            if (index >= 0 && index < occupied.Length && occupied[index] == ticket)
            {
                occupied[index] = null;
                reveal.Cancel(index);
                if (index < objectViews.Length)
                    objectViews[index]?.Hide();
                formatting[index]?.Clear();
                if (slots[index] != null)
                {
                    slots[index].text = string.Empty;
                    slots[index].fontStyle = styles[index];
                }
            }
            ticket.Board = null;
            ticket.Slot = -1;
        }

        #endregion
        #region Validation

        /// <summary>Checks the scene slots, name mappings and active reveal settings.</summary>
        /// <param name="warning">First issue to fix, or an empty string when valid.</param>
        /// <returns>True when the board can accept orders.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Order Board needs a unique ID and distinct assigned 3D text slots.";
            if (string.IsNullOrWhiteSpace(identity) || slots == null || slots.Length == 0)
                return false;
            System.Collections.Generic.HashSet<TMP_Text> unique = new System.Collections.Generic.HashSet<TMP_Text>();
            foreach (TMP_Text text in slots)
                if (text == null || !unique.Add(text) || !text.transform.IsChildOf(transform)
                    || text is TextMeshProUGUI && (text.canvas == null || text.canvas.renderMode != RenderMode.WorldSpace))
                    return false;
            // Matching Orders needs a name for every scene slot.
            warning = "Choose Queue or Matching Orders and enter one catalog name per text slot in Matching Orders.";
            if (mode is not (OrderBoardMode.Queue or OrderBoardMode.MatchingOrders)
                || mode == OrderBoardMode.MatchingOrders && (orderNames == null || orderNames.Length != slots.Length
                    || Array.Exists(orderNames, string.IsNullOrWhiteSpace)))
                return false;
            if (showSlotObjects)
            {
                // Check delays only when the board uses staggered reveals.
                warning = "Slot reveal delays must be finite and non-negative.";
                if (staggerSlotObjects && (!float.IsFinite(slotObjectDelay) || slotObjectDelay < 0f
                    || slotObjectDelays != null && Array.Exists(slotObjectDelays,
                        delay => delay is { Override: true } && (!float.IsFinite(delay.Delay) || delay.Delay < 0f))))
                    return false;
                // Toggling a slot object must leave the board active.
                warning = "Assign distinct scene objects in text-slot order. Do not assign the board or one of its parents.";
                if (slotObjects == null || slotObjects.Length > slots.Length)
                    return false;
                System.Collections.Generic.HashSet<GameObject> objects = new System.Collections.Generic.HashSet<GameObject>();
                foreach (GameObject target in slotObjects)
                    if (target != null && (!objects.Add(target) || transform.IsChildOf(target.transform)
                        || gameObject.scene.IsValid() && !target.scene.IsValid()))
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
