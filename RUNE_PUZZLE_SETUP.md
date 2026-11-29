# Rune card-combination setup

## Runtime behavior

A physical rune becomes available after the player examines/interacts with it in Exploration. The rune can then be solved by offering the exact number of cards in the card game. Card offers are not timed.

The staged card order is checked when orderSensitive is enabled. When it is disabled, the same values are accepted in any order. Solved and discovered flags persist through PuzzleManager (or PlayerPrefs if no PuzzleManager exists).

## Scene setup

1. Add RuneOfferingListener to the same GameObject as the scene's CardOfferingController.
2. For each rune object, add a Collider and RuneInteractable. The collider should cover the visible engraving/poster area and be on a layer hit by the interaction ray.
3. Give each rune a unique runeId. Set its cardValues to the rank values used by Card.cardValue (Ace=1, 2–10, Jack=11, Queen=12, King=13).
4. Set orderSensitive for runes whose arrow or other clue specifies an input direction. For example, 2, 4, 7 with this enabled requires the player to stage those cards in that order. Set it off when the rune has no order clue.
5. Optionally assign a TextMeshPro object and enable writeValuesToText to display the recipe during greybox testing.
6. Add a reward or progression action to onRuneSolved in the Inspector. It fires once, after a correct offer.

## The wall compartment

The timed light-switch puzzle remains separate from card input. Its solved action should reveal/open the small wall compartment beside the switches and grant the +2 starting-gold collectible. Place the next note and another rune inside that compartment. Give the hidden rune its own collider, unique ID, recipe, and reward action; it will work with the same listener. The note can reveal or hint at the next rune without changing the card-input rules.
