# °❀⋆.ೃ࿔*:･ little-bloom-shop °❀⋆.ೃ࿔*:･

## WEEK 11 - Realistic wrapping, encyclopedia, order notepad and voices

**New flower**
- White daisy modeled in Blender, added to the scene with its own vase

**Realistic wrapping and ribbon**
- The wrapping paper is soft: it bends and drapes around the bouquet and is laid as a rhombus
- Paper and ribbon stay soft in the hand while you carry them
- A glowing halo shows where to place the paper
- New ribbon bow modeled in Blender, with tails that swing with physics
- Better flower arrangement inside the bouquet

**Flower Encyclopedia**
- A real 3D book on the desk: the cover opens and the pages bend and curl when they turn
- Touch the right half for the next page, the left half for the previous one
- 19 illustrated pages designed in Canva, one for each flower and color: feeling, perfect for, description and a "did you know?"
- Flowers you have not discovered yet show a locked page

**Order notepad**
- Orders are written on a notepad with a spiral, each order on its own page
- When a new customer comes, lift the page over the spiral to turn it
- Leaf back through older orders like in a real notepad
- Pull a turned page off the spiral: it tears off and crumples into a paper ball in your hand, ready to be thrown in the trash
- A wooden TAKEN stamp: pick it up and stamp the order to take it

**Voices**
- Every customer reads their order out loud when it appears, with a voice that fits their gender and age
- When the bouquet is delivered, the customer reads the review: the stars in words and their reply
- The encyclopedia has its own narrator voice that reads the pages, with pauses between sections
- A small speaker icon on each page plays the voice again, tap again to stop; nothing plays just by walking close
- Only one voice talks at a time, and the music goes quieter while someone is talking

**Use of AI**
- The voices were generated with Kokoro, an open-source AI text-to-speech model (Apache 2.0), from the order and page texts
- An AI assistant (Claude) helped write the scripts for the voices and for the notepad

**Next steps**
- Sunflower and tulip models
- Wall panel with achievements that unlock flowers
- A small card attached to the bouquet
- A cozier shop and a playtest in the lab

**Demo Video**
https://drive.google.com/file/d/11VK0bxZpkdBfdf_TktyqscAyfHrgRjpx/view?usp=sharing

## WEEK 10 - Sounds, effects, guide mode and new flowers

**Guide mode**
- The next object to use gets a pulsing golden outline (sign → notebook → paper → vases → flaps → ribbon → bell)
- Cut scraps and the trash bin glow so you know what to throw away
- Can be turned on/off from a button in the shop

**Sounds and effects**
- Every interaction has a sound, a small particle effect and a controller vibration: picking and placing flowers, refilling vases, cutting, wrapping, tying the ribbon, throwing in the trash, ringing the bell
- Scissor blades glow when a stem is between them
- Background music, day and evening ambience, door bell and sign flip

**New content**
- Daffodil and carnation (pink, red, white, yellow) modeled in Blender
- New wrapping wall: wooden panel, pipe rack for paper rolls, ribbon spool rack, shelf and lamps (same mechanics)
- Animated VR hands

**Fixes**
- Anything can be thrown in the trash bin, except the scissors

**Next steps**
- Daisy, sunflower and tulip models
- Notebook and encyclopedia as real 3D books 
- Wall panel with achievements that unlock flowers
- A cozier shop and a playtest in the lab

**Demo Video**
https://drive.google.com/file/d/147H9DNydugxlMmY-uk51Vtzzg5zVm41b/view?usp=sharing

## WEEK 9 - New Flower Models

**Flowers**
- Lavender modeled in Blender
- White calla lily modeled in Blender, with a painted petal gradient texture and two-sided petals
- Lilies (pink, white, orange), white rose and filler plants (baby's breath, eucalyptus, fern)
  
**Demo Video**
Showcases the new flower models in an order and the overall working game loop
https://drive.google.com/file/d/19MSGSAMamI1q5lm3VYWrx2Ykv6gBh5dF/view?usp=sharing

<img width="300" height="250" alt="image" src="https://github.com/user-attachments/assets/38573b97-76e2-40c2-b646-515395b6794e" />
<img width="300" height="250" alt="image" src="https://github.com/user-attachments/assets/04c978da-12db-4d2a-81c6-c24483224595" />
<img width="300" height="250" alt="image" src="https://github.com/user-attachments/assets/154e98b7-973d-42f8-a986-0bd87d20debd" />
<img width="300" height="250" alt="image" src="https://github.com/user-attachments/assets/48be77d6-7fc9-4ef3-9179-12e1d14b8978" />
<img width="300" height="250" alt="image" src="https://github.com/user-attachments/assets/3a7039ba-ddd3-428a-8e86-2797eeba0a78" />


## WEEK 8 - Progress update - full game loop
The full game can now be played in `ver2_scene`: open the shop, take 3 orders, deliver the bouquets, get stars, unlock flowers and close at sunset.

**Orders and feedback**
- 9 orders, 3 per day, written in a notebook on the main desk
- Tap an order to take it: a *TAKEN* stamp appears
- Leave the bouquet on the desk and ring the bell to deliver it
- The bouquet is compared with the flowers that fit the order: 3 stars if all match, 2 if at least half match, 1 otherwise
- The customer answers with a short line, happy or not

**Day cycle and progress**
- Flip the sign to *OPEN* to start the day
- The sun (directional light) moves after each order, then sunset and the sign goes to *CLOSED*
- When the shop closes, it cleans itself and the vases refill
- 3 stars = 100 points, 2 stars = 50 points; at 100 points an empty vase unlocks a new flower
- The unlock bar never goes down

**Flowers and meanings**
- Encyclopedia with the meaning of each flower
- Roses modeled in Blender: one model in red, pink and yellow (switched through materials)
- Red hibiscus modeled in Blender
- Two-sided petals, so you can't see inside the flowers in VR
- The other flowers are still placeholder shapes, with a label and their meaning above the vase

**Fixes after testing**
- A grey cone appeared on the table after the first order: the vase refill was also copying the bouquet. Now every order resets the same way and the bouquet returns to the table
- The text in the notebook kept changing size: it is now fixed
- Scissors were hard to grab: bigger grab area, they follow the hand directly and the cutting zone is thicker
- In *Toggle* mode, buttons, the bell and the notebook kept the hand attached: they now release it on their own
- Flowers rolled off the paper: they now lie flat until the bouquet is wrapped
- A bouquet placed low on the desk was not detected: the delivery zone is now more tolerant

**How to test**
1. Open `Assets/Scenes/ver2_scene`.
2. With keyboard and mouse: choose *Little Bloom > Grab Mode > Toggle*, then press Play.
3. With a headset (Meta Quest through Meta Horizon Link, set as the OpenXR runtime): disable *XR Device Simulator*, choose *Little Bloom > Grab Mode > Hold*, then press Play.

**Next steps**
- Realistic paper that folds with the hands
- Stem length rules (too short is rejected, too long is trimmed)
- Replace placeholder shapes with the 6 remaining flower models
- Sound and effects (order bell, scissors, unlock sparkles)
- A cozier shop: plants, shelves, lamps
- Encyclopedia and notebook with turning pages, and a small card attached to the bouquet

**Demo Video:**
https://youtu.be/3TFZcxbW7lc

═══════════ 𖥸 ══════════════════ 𖥸 ══════════════════ 𖥸 ═══════

**[Week 6]Demo Video Drive Link:**
https://drive.google.com/file/d/1kdwWvIfW0L2KpiFDxMmt3UxR3OAn-UHC/view?usp=sharing

═══════════ 𖥸 ══════════════════ 𖥸 ══════════════════ 𖥸 ═══════
## Homework 5 - Main Modules Drive file link:
https://docs.google.com/document/d/19RDNcZnWwaI27ksSdP15-Ie_d5avW4mUBEgfftjBVFg/edit?usp=sharing
## Grayboxing Walkthrough video on Drive:
https://drive.google.com/file/d/1lJ1_A30Rj6SZNKCCmBrZg7cjF7LyfVkx/view?usp=sharing

══════════ 𖥸 ══════════════════ 𖥸  ══════════════════ 𖥸 ══════
## Homework 4 - State of the Art Drive file link:
https://docs.google.com/document/d/16KWIdD0L0KLZMJauUc8GYrGf3vM_UIoWQlHobRKQ1H0/edit?usp=sharing
