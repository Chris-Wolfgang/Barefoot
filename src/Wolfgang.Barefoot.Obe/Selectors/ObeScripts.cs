using System.Text.Json;

namespace Wolfgang.Barefoot.Obe.Selectors;

/// <summary>
/// Every script Obe runs inside the booking site's page, beside <see cref="ObeSelectors"/>
/// (Barefoot#85). A script only finds elements and hands back their texts; what the texts mean is
/// read in C# by Obe's readers, so a script never decides a price, a count or a code.
/// </summary>
public static class ObeScripts
{
    /// <summary>
    /// The script line that finds a room card from the leaf holding its <c>Category Code:</c>,
    /// shared by <see cref="RoomCards"/> and <see cref="MarkRoomDetails"/> so both find the same card.
    /// </summary>
    private const string CardOf =
        """
          const cardOf = leaf => {
            let node = leaf;
            for (let up = 0; up < 6; up++) {
              node = node.parentElement;
              if (!node) { return null; }
              const text = node.textContent || '';
              if (/Category Level/.test(text) && /(\$|SOLD OUT)/.test(text)) {
                return (text.match(/Category Code:/g) || []).length === 1 ? node : null;
              }
            }
            return null;
          };

        """;



    /// <summary>
    /// The whole markup of the page, from which the catalog readers take the airport and resort
    /// lists the page carries in its data (docs/API-NOTES.md, "Catalogs").
    /// </summary>
    public const string PageMarkup = "() => document.documentElement.outerHTML";



    /// <summary>
    /// True once the resort list on the Vacation form has its options (more than the empty first one).
    /// </summary>
    public const string ResortListReady =
        """
        () => (document.querySelector("select[name='rstCode']")?.options.length ?? 0) > 1
        """;



    /// <summary>
    /// Whether the visible dates form shows the check-out date: <c>shown</c>, <c>empty</c> while it
    /// still reads <c>Check-Out Date</c>, or <c>missing</c> when there is no dates form.
    /// </summary>
    public const string CheckOutState =
        """
        () => {
          const forms = [...document.querySelectorAll('#datesForm')];
          const form = forms.find(f => f.offsetParent !== null) || forms[0];
          if (!form) { return 'missing'; }
          return [...form.querySelectorAll('button')].some(b => /Check-Out Date/i.test(b.innerText || '')) ? 'empty' : 'shown';
        }
        """;



    /// <summary>
    /// The texts of every room card on the Room step, as JSON:
    /// <c>{"cards":[{"name","levelText","codeText","priceText","statusText"}],"unmatched":N}</c>.
    /// A card is found from each leaf that holds <c>Category Code:</c>, walking up at most six
    /// parents to the first element that also holds <c>Category Level</c> and a price or
    /// <c>SOLD OUT</c>, and holds one category code only (docs/API-NOTES.md, "Room cards").
    /// A leaf with no such card is counted in <c>unmatched</c>, never guessed at.
    /// </summary>
    public const string RoomCards =
        "() => {\n" + CardOf +
        """
          const leaves = [...document.querySelectorAll('body *')]
            .filter(el => el.children.length === 0 && /Category Code:/.test(el.textContent || ''));
          const cards = [];
          let unmatched = 0;
          for (const leaf of leaves) {
            const card = cardOf(leaf);
            if (!card) { unmatched++; continue; }
            const lines = (card.innerText || '').replace(/\r/g, '').split('\n').map(l => l.trim()).filter(l => l.length > 0);
            const after = label => {
              const at = lines.filter(l => l.startsWith(label));
              if (at.length !== 1) { return ''; }
              const rest = at[0].slice(label.length).trim();
              return rest || (lines[lines.indexOf(at[0]) + 1] || '');
            };
            const levelAt = lines.findIndex(l => l.startsWith('Category Level:'));
            const priced = lines.filter(l => l.includes('$'));
            const status = lines.filter(l => /SOLD OUT|ROOMS? LEFT/.test(l));
            cards.push({
              name: levelAt > 0 ? lines[levelAt - 1] : '',
              levelText: after('Category Level:'),
              codeText: after('Category Code:'),
              priceText: priced.length > 0 ? priced.join(' ') : null,
              statusText: status.length > 0 ? status.join(' ') : null
            });
          }
          return JSON.stringify({ cards, unmatched });
        }
        """;



    /// <summary>
    /// What <see cref="MarkRoomDetails"/> answers when it has marked the button.
    /// </summary>
    public const string Marked = "marked";



    /// <summary>
    /// True once the Flights step shows a round trip, or says it has none.
    /// </summary>
    public const string ItinerariesLoaded =
        """
        () => document.querySelector("[data-testid^='card-itinerary-']") !== null
          || /\b0 ROUNDTRIPS MATCHING\b/.test(document.body.innerText || '')
        """;



    /// <summary>
    /// Opens the legs of every round trip by clicking each summary that is not open yet, and answers
    /// how many summaries there are.
    /// </summary>
    public const string OpenItineraries =
        """
        () => {
          const summaries = [...document.querySelectorAll("[data-testid='card-itinerary-summary-ui']")];
          for (const summary of summaries) {
            if (summary.getAttribute('aria-expanded') !== 'true') { summary.click(); }
          }
          return String(summaries.length);
        }
        """;



    /// <summary>
    /// The texts of the Flights step as JSON, in the shape of <c>ItineraryListTexts</c>: the heading
    /// and the count line (each the one leaf text of that form, or every such text joined when there
    /// is not exactly one, which the reader refuses), and every round trip with its total, and per
    /// direction its stops, its overnight mark and the three texts of each leg. An overnight mark
    /// belongs to the direction whose stop count follows it on the card.
    /// </summary>
    public const string Itineraries =
        """
        () => {
          const text = el => el ? (el.innerText || '').replace(/\r/g, '').trim() : null;
          const leaves = [...document.querySelectorAll('body *')].filter(el => el.children.length === 0).map(text).filter(t => t);
          const one = found => found.length === 1 ? found[0] : found.join(' | ');
          const legsOf = (card, selector) => {
            const section = card.querySelector(selector);
            return section ? [...section.querySelectorAll("[data-testid='detail-card-ui']")].map(leg => ({
              flightNumberText: text(leg.querySelector("[data-testid='flight-number-ui']")) || '',
              departingText: text(leg.querySelector("[data-testid='departing-ui']")) || '',
              arrivingText: text(leg.querySelector("[data-testid='arriving-ui']")) || ''
            })) : [];
          };
          const cards = [...document.querySelectorAll("[data-testid^='card-itinerary-']")]
            .filter(card => /^card-itinerary-[0-9]+$/.test(card.getAttribute('data-testid')));
          return JSON.stringify({
            headingText: one(leaves.filter(t => /\([A-Z]{3}\) - .*\([A-Z]{3}\)$/.test(t))),
            countText: one(leaves.filter(t => /ROUNDTRIPS? MATCHING/.test(t))),
            cards: cards.map(card => {
              const stops = [...card.querySelectorAll("[data-testid='itinerary-stops']")];
              const marks = [null, null];
              for (const mark of card.querySelectorAll("[data-testid='itinerary-overnight']")) {
                const next = stops.findIndex(stop => mark.compareDocumentPosition(stop) & Node.DOCUMENT_POSITION_FOLLOWING);
                marks[Math.min(next < 0 ? stops.length - 1 : next, 1)] = text(mark);
              }
              const direction = (index, selector) => ({
                stopsText: text(stops[index]) || '',
                overnightText: marks[index],
                legs: legsOf(card, selector)
              });
              return {
                priceText: text(card.querySelector("[data-testid='room-flight-price']")) || '',
                outbound: direction(0, "[data-testid='departing-details-ui']"),
                return: direction(1, "[data-testid='returning-details-ui']")
              };
            })
          });
        }
        """;



    /// <summary>
    /// Marks the Room Details button of one room's card with
    /// <c>data-barefoot-pick="room-details"</c>, so that it is then clicked as a person clicks it
    /// (<c>ObeSelectors.MarkedRoomDetails</c>). Answers <see cref="Marked"/>, or <c>no-card</c> or
    /// <c>no-button</c>.
    /// </summary>
    /// <param name="categoryCode">The room's category code.</param>
    /// <returns>The script.</returns>
    /// <exception cref="ArgumentException"><paramref name="categoryCode"/> is not capital letters and digits.</exception>
    public static string MarkRoomDetails(string categoryCode)
    {
        if (!ObeSelectors.IsResortCode(categoryCode))
        {
            throw new ArgumentException("A category code is capital letters and digits.", nameof(categoryCode));
        }

        return
            "() => {" + CardOf
            + "const card = [...document.querySelectorAll('body *')]"
            + ".filter(el => el.children.length === 0 && /Category Code:/.test(el.textContent || '')).map(cardOf)"
            + ".find(found => found && new RegExp('Category Code:\\\\s*" + categoryCode + "\\\\b').test(found.innerText || ''));"
            + "if (!card) { return 'no-card'; }"
            + "const button = [...card.querySelectorAll('button, a')].find(b => /Room Details/i.test(b.innerText || ''));"
            + "if (!button) { return 'no-button'; }"
            + "button.setAttribute('data-barefoot-pick', 'room-details');"
            + "return '" + Marked + "'; }";
    }



    /// <summary>
    /// The text of the first visible element a CSS selector matches, or <see langword="null"/>.
    /// </summary>
    /// <param name="cssSelector">The CSS selector, put into the script as a JSON string.</param>
    /// <returns>The script.</returns>
    public static string TextOfVisible(string cssSelector) =>
        "() => { const found = [...document.querySelectorAll(" + JsonSerializer.Serialize(cssSelector) + ")]"
        + ".find(el => el.offsetParent !== null); return found ? (found.innerText || '').trim() : null; }";
}
