# ImageSourcePerf.Maui
Repro app demonstrating poor performance when rapidly changing Image Source properties. Image source swaps thrash layout under fixed constraints, tanking frame rate.

In practice, this is a major, cross-platform contributing factor to UI stutter / jank when scrolling through elements that contain `Image` controls.

## Summary
Rapidly updating the Source of `<Image />` controls forces MAUI to keep re-running layout even when the view is already size-constrained. With a release build on a real iOS device, swapping 100 images every ~16 ms in the attached benchmark app averaged ~26 FPS. Switching the same grid to a Skia-backed control (which does not ask layout to recompute) sustains ~60 FPS, demonstrating that the bottleneck is the redundant measuring work in the stock control.

## Reproduction
Build and deploy this benchmark app to a physical iOS or Android device under release configuration (I didn't test the other targets).

Leave UseSkia unchecked so the page renders a 10 × 10 grid of MAUI Image controls, each constrained to 20 × 20 in an absolute grid.

Start the 16 ms refresh timer to rapidly randomize every Image.Source.

Observe the frame-rate drop (≈ 26 FPS on my physical iOS device) and the main-thread flame chart dominated by layout work. Toggle UseSkia to swap in the cusomt Skia control; the frame rate jumps back to ≈ 60 FPS under the same update cadence.


https://github.com/user-attachments/assets/b6d4abec-c497-4313-b4be-dccad142589c


<img width="1710" height="548" alt="image" src="https://github.com/user-attachments/assets/d9643d41-a141-4098-bef9-28b3b8b1acd4" />


## Impact
This is not an edge case: any scrolling gallery (e.g., a CollectionView with a fixed-size data template that contains an Image) suffers. Even a single constrained Image inside an otherwise simple template can wreck smooth scrolling when the data source refreshes frequently (i.e., fast scrolling), because every bitmap swap propagates a full measure/arrange up the visual tree.

Anecdotally, I was able to achieve smooth 'media gallery' scrolling in my MAUI app by using the custom SkiaImageView control included in this project instead of the standard `Image` control. The difference is extreme (espcially in debug builds).

## Potential fix
Teach the shared ImageElement logic to skip InvalidateMeasureInternal when layout has already pinned the element’s size. The heuristic can use the existing VisualElement.Constraint flag along with the rendered width/height to decide when to skip invalidation, so fixed-size images just redraw instead of triggering another layout pass.

This suggestion came from Codex/GPT. I didn't test it out, but it sounds promising.

Something like this in `ImageElement.cs`:

```c#
		static void InvalidateIfNeeded(VisualElement imageElement)
		{
			if (imageElement == null)
				return;

			if (!ShouldSkipInvalidate(imageElement))
			{
				imageElement.InvalidateMeasureInternal(InvalidationTrigger.MeasureChanged);
			}
		}

		static bool ShouldSkipInvalidate(VisualElement imageElement)
		{
			if (imageElement.Constraint != LayoutConstraint.Fixed)
				return false;

			if (!(imageElement.Width > 0) || !(imageElement.Height > 0))
				return false;

			return true;
		}
```

Then replace the two calls to `InvalidateMeasureInternal(..)` with `InvalidateIfNeeded(..)`

