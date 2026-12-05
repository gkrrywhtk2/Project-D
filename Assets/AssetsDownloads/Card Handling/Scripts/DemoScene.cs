using UnityEngine;
using System.Collections;
using CardHandling;

namespace CardHandling
{
    public class DemoScene : MonoBehaviour
    {
        //demo script, an example of creating cards and moving them

        public CardSlot deck;
        public PlayerHand hand;

        void Start()
        {
            StartCoroutine(DemoSceneStart());
        }

        private IEnumerator DemoSceneStart()
        {
            yield return new WaitForSeconds(0.1f);

            CardUI cardUI = FindFirstObjectByType<CardUI>();

            //create ten random cards in the deck
            for (int i = 0; i < 10; i++)
            {
                CardValue value = (CardValue)Random.Range(0, 13);
                CardSuit suit = (CardSuit)Random.Range(0, 4);
                cardUI.CreateCard(value, suit, (CardStyle)Random.Range(0, 3), value.ToString() + " " + suit.ToString(), slot: deck);
            }

            yield return new WaitForSeconds(0.1f);

            //draw all the cards to hand, and flip them, then shake them
            while (deck.cards.Count > 0 && !hand.IsFull)
            {
                StartCoroutine(WaitThenFlipAndShakeCard(deck.TopCard));
                cardUI.MoveCardToHand(deck.TopCard, hand);
                yield return new WaitForSeconds(0.2f);
            }
        }

        private IEnumerator WaitThenFlipAndShakeCard(Card card)
        {
            yield return new WaitForSeconds(0.25f);
            card.Flip();

            yield return new WaitForSeconds(1.3f);
            card.Shake();
        }
    }
}