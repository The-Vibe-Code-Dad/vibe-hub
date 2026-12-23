# Library cover sizing

### Round 1 · Image sizing

1. **What determines the shape?** The image's original width and height. Library fits the entire image within the selected tile size. A custom portrait cover can replace a landscape box without being cropped or stretched. No extra case or platform strip is drawn. The implementation follows [web.dev's responsive image guidance](https://web.dev/learn/design/responsive-images).

2. **What happens before artwork arrives?** The platform sets an approximate shape for the placeholder, such as a square for Game Boy and a wide rectangle for Nintendo 64. The [PacSam size guide](https://www.pacsam.ca/en/retro-game-box-protectors/) informed the defaults. Unrecognized platforms use the existing wide tile until a picture loads. A broken image returns to the initials. No profile changes or new downloads are needed.

### Round 2 · Selection and verification

3. **Can different cover heights change which button receives Select?** Each row keeps its buttons the same height and aligns their captions. Only the cover changes size when a picture arrives. Grouped titles show the count beside the platform. The checks follow Google's [directional navigation](https://developer.android.com/design/ui/tv/guides/foundations/navigation-on-tv), [focus indicators](https://developer.android.com/design/ui/tv/guides/styles/focus-system) and [keyboard focus](https://web.dev/learn/accessibility/focus) guidance.

4. **What was verified?** Following [Google's code review guidance](https://google.github.io/eng-practices/review/reviewer/looking-for.html), the shared test in `Windows/Tests/library-covers.test.cjs` checks all five layouts, custom artwork, missing files, late image replacement and narrow tiles. Arrow navigation, simulated controller Select, Back and focus restoration passed in headless Edge for both interfaces. A physical gamepad and native Linux WebKit remain untested.
