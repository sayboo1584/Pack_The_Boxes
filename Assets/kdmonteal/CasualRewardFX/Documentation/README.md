# Casual Reward & UI Juice FX
**by kdmonteal.studio** · Unity 6000.0+ · Built-in Render Pipeline & URP · Mobile-optimized

23 stylized particle effects + 7 drop-in "UI Juice" components to make rewards in casual mobile games feel great. Includes a Holiday set (fireworks, snow, gifts, candy) for Christmas and New Year live events.

## Quick start
1. Open `Scenes/Demo_RewardFX` and press Play.
2. Drag any prefab from `Prefabs/Reward` or `Prefabs/Holiday` into your scene, or play it from code:

```csharp
using KDMonteal.RewardFX;

public GameObject coinBurst;
void OnLevelComplete() => RewardFX.Play(coinBurst, transform.position);
```

`RewardFX.Play` pools instances automatically; one-shot effects return to the pool when finished.
Looping effects (SparkleTwinkle, GemShine, MagicTrail, RewardGlowLoop, Snowfall, FireworkShow) keep playing until you call `RewardFX.Stop(ps)`.

## Effects on top of UI
Particles render over UI when the Canvas uses **Screen Space - Camera** (or World Space). Effects use Sorting Order 100.
```csharp
RewardFX.PlayAtUI(starBurst, myButtonRectTransform);
```

## Effects
**Reward:** CoinBurst, CoinRain, StarBurst, SparkleTwinkle (loop), ConfettiBurst, ConfettiCannon, LevelUp, ComboRing, HeartPop, GemShine (loop), ChestOpen, PickupGlint, MagicTrail (loop), ButtonClickPop, RewardGlowLoop (loop).
**Holiday:** FireworkBurst, FireworkShow (loop), Snowfall (loop), SnowPuff, GiftOpen, CandyBurst, HolidayConfetti.

## UI Juice components (no tween library needed)
| Component | What it does |
|---|---|
| `UIFlyToTarget` | Coins/gems burst out and fly along curves to a counter, punching it on arrival. |
| `UICountUp` | Animated number counter. Works with Text, or TextMeshPro via `onTextChanged`. |
| `UIPunchScale` | Elastic punch. Call `Punch()` from a Button event. |
| `UIPulse` | Idle breathing/wobble to draw attention. |
| `UIShine` | Light sweep across buttons (uses RectMask2D, no custom shader). |
| `UIStarRating` | "Level complete" stars slam in one by one with FX. |
| `UIFloatingText` | "+100" pop-up text: `UIFloatingText.Spawn(rect, "+100", Color.yellow)`. |

## Customizing
* Recolor: change *Start Color* on the particle system, or `_TintColor` / `_Intensity` on the material.
* Resize: scale the prefab transform (Scaling Mode = Hierarchy), or pass `scale` to `RewardFX.Play`.
* All textures are 256px and share one unlit shader (`KDM/FX/ParticleUnlit`), so they batch well on mobile.
* `Tools > kdmonteal > Casual Reward FX > Rebuild All` regenerates materials, prefabs and the demo (overwrites your edits to the default prefabs).

## Support
kdmonteal.studio@gmail.com · Instagram/YouTube @kdmonteal.studio
