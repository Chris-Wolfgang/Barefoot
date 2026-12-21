namespace Wolfgang.Barefoot.Obe.Selectors;

/// <summary>
/// Every script Obe runs inside the booking site's page, beside <see cref="ObeSelectors"/>
/// (Barefoot#85). A script only finds elements and hands back their texts; what the texts mean is
/// read in C# by Obe's readers, so a script never decides a price, a count or a code.
/// </summary>
public static class ObeScripts
{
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
        """
        () => {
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
}
