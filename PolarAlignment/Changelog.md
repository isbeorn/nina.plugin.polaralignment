# Changelog

## Version 2.2.9.1

- Fixed a memory leak: every Three Point Polar Alignment instruction that was created or copied stayed in memory until N.I.N.A. was closed.

## Version 2.2.9.0

- Converted weather relative humidity from percent (0–100%) to the 0–1 fraction expected by atmospheric refraction calculations, with fallback for invalid readings.
- Rejected duplicate or collinear three-point measurements with a clear error instead of reporting a bogus zero-vector polar axis solution.
- Fixed a crash (`OverflowException`) during automated RA slews when a mount reports an empty rate list or a minimum supported rate higher than the configured Move Rate, and respected telescope settle time and cancellation in unconnected manual mode.
- Fixed missing binning fallback when cloning sequence items and fixed an image-scale calculation bug when binning was unset.
- Enabled sidereal tracking before the first exposure when "Start from current position" is active in automatic mode, preventing an untracked first measurement.
- UPAS automated adjustments: Prevented small measurement jitter near alignment from resetting the learned response model into a large re-probe, and scaled solver damping so fine-geared axes respond reliably.
- Legacy error calculation and correction overlay now apply atmospheric refraction parameters consistently when projecting target destinations, reducing low-altitude bias.
- Continuous error estimator: Reject unconverged estimates with large residuals (> 10") as unstable and pause automated adjustments when the field is near zenith (>= 85° altitude).
- Continuous error estimator: Modeled sidereal tracking around the misaligned mount axis so elapsed time during adjustments no longer introduces drift into the reported polar error.
- Selecting a reference star on the live image now updates only the overlay and no longer alters the reported polar error or feeds duplicate observations into automated adjustments.
- Plate-solved measurements now freeze their timestamp to the image exposure midpoint instead of the live clock at solve completion, preventing slow or variable plate solves from skewing initial and live alignment errors.
- Continuous error estimator: Fixed an altitude-axis rotation bug that left a residual azimuth and altitude error after correcting large initial two-axis misalignments.

## Version 2.2.8.0

- UPAS: Fixed automatic alignment getting stuck on large azimuth errors while repeatedly adjusting altitude, including when altitude was already close to alignment.
- UPAS: Improved fine adjustments near the alignment tolerance and reduced unnecessary probing of an already aligned axis.
- External controllers can now be selected from the "Polar Alignment System" list. Available controllers appear automatically and are removed when they disconnect.
- TPPA waits for the selected controller and its hardware to be ready before taking the three reference measurements. A disconnected or unresponsive controller now ends the alignment with an error.
- Fixed pause and resume getting stuck while waiting for an external controller. External alignments now respect the "Auto pause" setting.
- External alignments now require two consecutive measurements within the alignment tolerance before completing.
- Improved support for multiple external controllers: the list keeps a stable order and a running alignment stays with its selected controller.
- Controller availability notifications now close automatically, and the status bar shows when TPPA is waiting for the controller or its hardware.
- Corrected the adjustment settings shown when an external controller is selected.
- Added support for external polar alignment controller plugins, including MLAstro RPA, through N.I.N.A.'s message broker.
- External alignment supports pause, resume, stop and settling between measurements. Pausing or stopping prevents pending adjustment moves from starting.
- The alignment panel keeps the final error values visible until the next run starts.

## Version 2.2.7.0

- OAPA: Added controller-managed automatic alignment for devices that support the OAPA protocol. OAPA boards require reference firmware 1.3.3 or later for automatic alignment; manual moves remain available on older firmware.
- OAPA: Added automatic calibration of both axes' movement scale and backlash. Calibration can use an active alignment's measurements or capture its own frames, and the results are saved in the OAPA settings.
- OAPA: Movement calibration factors can also be calculated from the gear ratio, motor steps per revolution and microstepping.
- OAPA: Added WiFi connections alongside USB.
- OAPA: Added a directional control pad with selectable move sizes and a STOP button for both axes.
- OAPA: Added "Set Home" and "Go Home" for the current connection session.
- OAPA: Added separate backlash modes and microstepping settings for each axis. Calibrated movement speeds are shown in arcminutes per second.
- OAPA: The maximum correction size now follows the connected controller's limit. Values above 120 arcminutes require confirmation.
- OAPA: The control panel now shows the latest azimuth, altitude and total alignment error, plus the connected controller's firmware version.
- OAPA: Controller diagnostic messages are included in the N.I.N.A. log with firmware 1.3.1 or later.
- OAPA: Improved compatibility with firmware 1.2.2, connection to boards that restart over USB and recovery from serial disconnections.
- OAPA: Fixed calibration waiting indefinitely when started immediately after an alignment ends.
- OAPA: Imaging pauses while the controller moves the axes and resumes when the move finishes.

## Version 2.2.6.7
- Fixed UPAS azimuth backlash compensation.

## Version 2.2.6.6
- Increased automated adjustment X-axis probing from 1 to 10 units to account for its coarser response while preserving the 1-unit Y-axis probe.

## Version 2.2.6.5
- Automatic completion now requires 2 consecutive solves below the alignment tolerance before finishing, so a single lucky solve cannot end a non-converged procedure. While a below-tolerance result awaits confirmation, automated corrections hold still so the confirmation solve measures the same state.

## Version 2.2.6.4
- Alignment Tolerance now accepts decimal values (e.g. `0.5` = 30 arcseconds). The instruction template bound the field with `UpdateSourceTrigger=PropertyChanged`, which re-parsed the text on every keystroke and silently swallowed the decimal separator — only integers could effectively be typed. The binding now commits on focus loss with `StringFormat 0.##`. Same fix applied to the Options "Default Alignment Tolerance" field; tooltips and the pre-flight validation message updated accordingly.

## Version 2.2.6.3
- Improved correction-loop performance by avoiding star detection until a reference star is manually selected, then projecting that locked star between frames and re-detecting only after 120 seconds, a field shift over 0.5 degrees, or an outside-image projection.

## Version 2.2.6.2
- Fixed TPPA cancellation during plate solving so skipping the sequence item does not surface ASTAP sidecar cleanup errors.

## Version 2.2.6.1
- Fixed a continuous-solver correction-loop failure when star detection returns no star list while reacquiring the reference star.

## Version 2.2.6.0
- Reworked the plugin options page into tabbed sections with built-in workflow, accuracy, warning-state, and troubleshooting guidance.
- Added descriptive tooltips for plugin settings and supported hardware adjustment panels.
- Added a run checklist and contextual guidance to the polar alignment workflow.
- Improved the FAQ and plugin description to better explain prerequisites, recommended sky positions, correction behavior, and troubleshooting.
- Added an experimental continuous error estimator option while keeping the legacy live error calculation as the default.
- Improved the live correction overlay so target and component lines stay anchored correctly on the selected reference star.
- Added a warning for correction fields near exact east or west when the experimental continuous estimator is enabled.
- Improved automated hardware adjustments, including direction handling, backlash behavior, movement timing, and recovery from failed moves.
- Hid manual hardware controls while automated adjustments are active.
- Corrected the polar-alignment log path documentation.

## Version 2.2.5.0
- Replaced AAPA/Avalon checkboxes with a single ComboBox selector (None / UPAS / AAPA) per code review feedback
- Common settings (reverse axes, backlash, automated adjustments) now displayed based on the selected system
- Eliminated code duplication by extracting shared base classes and interfaces for polar alignment systems
- Removed redundant UsePolarAlignmentSystem boolean in favor of enum-based selection

## Version 2.2.4.3
- Polar alignment tab in imaging now correctly pulls the binning settings from the plate solve settings on startup

## Version 2.2.4.2
- When polar alignment is started, guiding will be stopped automatically

## Version 2.2.4.1
- Polar alignment progress is now sent via message broker using message topic `PolarAlignmentPlugin_PolarAlignment_Progress` for other plugins to consume.

## Version 2.2.4.0
- Removed the position angle spread warning as it was not giving any useful information
- Instead the declination spread that the driver is reporting is now measured and a warning is shown if it exceeds 2 arcseconds. The declination axis should not move at all during measurements.

## Version 2.2.3.8
- Log mount position when connected on each measurement point

## Version 2.2.3.7
- Fix messagebroker message parsing for filter name

## Version 2.2.3.5
- Fixed the window popout not closing automatically after the polar alignment was within the set tolerance

## Version 2.2.3.4
- Fixed manual mode to work again without a mount being connected

## Version 2.2.3.2
- `PolarAlignmentPlugin_DockablePolarAlignmentVM_StartAlignment` will now process the message content to be able to adjust parameters as needed

## Version 2.2.3.1
- Added message broker subscription to message topic `PolarAlignmentPlugin_PolarAlignment_ResumeAlignment` to resume the procedure
- Added message broker subscription to message topic `PolarAlignmentPlugin_PolarAlignment_PauseAlignment` to pause the procedure

## Version 2.2.3.0
- Added an option to auto pause between continuous exposures

## Version 2.2.2.2
- Fixed an issue when multiple polar alignment instructions were placed in the sequence with custom binning

## Version 2.2.2.1
- Fixed an issue when the UPA Gear Ratio is changed that it will not be initialized with the changed ratio in the next session

## Version 2.2.2.0
- Fixed an issue when a weather device is connected but reporting 0 hPa pressure

## Version 2.2.1.0
- Added message broker broadcast for alignment error using message topic `PolarAlignmentPlugin_PolarAlignment_AlignmentError`
- Added message broker subscription to message topic `PolarAlignmentPlugin_DockablePolarAlignmentVM_StartAlignment` to start the procedure
- Added message broker subscription to message topic `PolarAlignmentPlugin_DockablePolarAlignmentVM_StopAlignment` to stop the procedure

## Version 2.2.0.1
- After slewing to the first point, added an explicit wait for the dome synchronization if a dome is connected

## Version 2.2.0.0
- Refraction correction will now be properly applied and the option `Adjust for refraction` should now correctly align to the true pole
- Observer elevation is now considered for all transformations

## Version 2.1.0.2
- Fixed an issue when using the UPA that the direction would constantly be reversed on each adjustment.
- When using the UPA it will no longer move a last time without re-evaluation when the alignment threshold has already been reached.
- Added options for UPA to reverse azimuth and altitude axes

## Version 2.1.0.1
- Polar Alignment Tolerance can now be set on instruction level. For example when you are running an automated polar alignment run and want to dial in the polar alignment in multiple phases and getting more precise in each step.
- Now showing UPA positions in automatic mode in addition to the already existing nudge direction

## Version 2.1.0.0
- The position angle spread between the three measurements is now measured. If it is too large, a warning will be shown.

### Integration for the [Avalon Universal Polar Alignment System](https://www.avalon-instruments.com/products-menu/accessories/universal-polar-alignment-system-detail)

#### New Setting: `Use Avalon Polar Alignment System?`
- When activated, the polar alignment routine will connect to the unit automatically after the third step, allowing you to remotely adjust the altitude and azimuth of your system.

#### New Setting: `Do automated adjustments?`
- When activated, this will connect to the UPA and slowly nudge the UPA to the target position automatically after the error has been determined. The control panel will not be shown as movements are done automatically.
- Ensure your gear ratio settings are roughly matched so that one step in the UPA results in an arcminute of movement. The default settings should work fine for the standard version of the UPA.
- Make sure your mount is roughly leveled.
- *Note: For this setting to work, you also need to set the `Polar Alignment Tolerance` to a non-zero value.*

## Version 2.0.2.0
- Automatically increase search radius on plate solve by 5 during solving of the first three points each time it fails

## Version 2.0.1.0
- After automated move to next point, wait for the telescope to indicate it is no longer slewing
- Use Snapshot mode for taking images during polar alignment

## Version 2.0.0.3
- Fixed issue where the TPPA instruction with a filter set would override the autofocus exposure time

## Version 2.0.0.1
- Fixed issue with serilog when PA error logging was enabled

## Version 2.0
- Updated plugin to work with latest major N.I.N.A. version

## Version 1.7.2.0
- It is now possible to pause in between the steps and continue after making the adjustments. Useful in case your image downloads and solves take a while.

## Version 1.7.1.0
- Add an option to continue tracking when TPPA is done. Use with caution to not run into pier collisions!
- Prepopulate the filter with the platesolving filter for defaults
- When refraction correction is enabled, the pole will now also be corrected for it to determine the initial error

## Version 1.7.0.0
- Show a loading spinner while a new image is waiting for a solve to update the error details. The spinner is shown in the total error details.
- Changed the error circle indicator to draw based on the image scale at 30 arcseconds, 1 arcminute and 5 arcminutes
- When latitude and longitude is set to 0 it was most likely never set (as these coordinates are inside the Atlantic ocean). A validation will now check for this and notify to set these values.
- Add a warning when initial error exceeds 2 degrees, that the adjustment phase will be error prone and that it is advised to run it again once the error was reduced
- A further warning when the error exceeds 10 degrees is shown, that the mount is too far off, the location is incorrect or that the RA axis was not moved exclusively

## Version 1.6.3.0
- Added a reset to defaults button
- Added an alignment tolerance to automatically finish polar alignment when below the given threshold

## Version 1.6.2.0
- Fixed an issue where the polar alignment would fail when output logging was enabled

## Version 1.6.0.0
- Enhanced the scaling of the error text for smaller resolutions
- Added an option to account for refraction (which needs further testing in live conditions)

## Version 1.5.3.0
- Gain should now be prepopulated by plate solve gain setting

## Version 1.5.1.0
- Added dome support by waiting for the dome to sync after moving the axis for both automated mode as well as manual mode when both the mount and dome is connected
- Improved manual mode when mount is connected to only get a plate solved image after movement is complete
- Adjusted status report slightly

## Version 1.5.0.0
- When moving near the pole in automated mode and having multiple degrees of PA error, the warning that the mount did not move far enough was shown, even when the mount did indeed travel far enough
- This was caused by comparing the actual solved image RA with the starting RA, but now it will compare the drivers reported RA where the mount thinks it is
- Comparing the actual solved RA does lead to this error, as the axis of the mount is shifted and the circle is not perfectly aligned with the pole
- Fixed an issue when solving succeeded, but star detection did not detect any stars, that the algorithm should no longer fail but use the center of the image instead

## Version 1.4.1.0
- With nightly 1.11 #165 the star detector became incompatible. This version will make it compatible again.

## Version 1.4.0.0
- The plugin now logs the amount of error into `User Documents >> N.I.N.A >> PolarAlignment` when activated in the options
- Added validation when telescope is connected but at park
- Fixed that filter is not saved when saving the instruction as part of an advanced sequence

## Version 1.3.7.0
- In addition to left/right the error display will also include east/west
- Fixed that the altitude error for southern hemisphere was flipped
- Added a toggle to be able to start from the current mount position instead of slewing to a specific alt/az
- Added an expander to the imaging tab tool panel to collapse the options

## Version 1.3.6.0
- Added the individual steps as progress and mark them visually as completed to give the user a better indication of the completion of individual steps
- Added a new color option for the completed steps color

## Version 1.3.5.0
- The manual mode now also works in full blind mode without any telescope connection. A blind solver needs to be setup.
- Added the validation messages to imaging dock to see why the routine cannot be started

## Version 1.3.4.0
- Adjusted plugin description with new markdown syntax

## Version 1.3.3.0
- Fix DefaultAzimuthOffset to be correctly applied in the southern hemisphere as azimuth 180° + offset (instead of 0° + offset)

## Version 1.3.2.0
- Remove the compensation when the automated slew did not reach the expected distance. The various mount drivers differ too much to determine a clever compensation model
- Instead the slew timeout factor can be adjusted. See the [FAQ for details](https://bitbucket.org/Isbeorn/nina.plugins/src/master/NINA.Plugin.Notification/NINA.Plugins.PolarAlignment/FAQ.md)
- In manual mode, wait for the telescope to not report *slewing* before trying to solve

## Version 1.3.1.0
- Improved the target distance check for more tolerance and better compensation

## Version 1.3.0.0
- Added a new "Manual Mode", for mounts that are either no goto mounts or do not implement the necessary interfaces for automated point retrieval
- Further refactoring to reduce code duplication

## Version 1.2.2.0
- Added a check, when the target distance was not reached within one degree to reslew again until the target distance is reached. This can happen when the move rate is less than advertised inside the mount driver.
- Fix an issue when running Three Point Polar Alignment on the imaging tab that it won't be started again after the first iteration.

## Version 1.2.1.0
- Reveal "Default Altitude Offset" and "Default Azimuth Offset" to alter the initial coordinates that are getting preset
- Optimize some of the default settings
- Internal refactorings to reduce code duplications as well as layout improvements
- Check if the camera is free to use when starting the routine out of the imaging tab. If the camera is in use, the play button will be disabled.
- When starting the polar alignment out of framing the camera will be blocked during the routine, to not allow other areas to take control of the camera.

## Version 1.2.0.1
- Fixed an issue when moving the axis would traverse over 24h right ascension - leading to an incorrect distance moved

## Version 1.2.0.0
- The plugin is now also available in the imaging tab to be started directly there instead of inside the sequence.
- A new button inside the tools pane in the imaging tab on the top right is available to open the polar alignment tool

## Version 1.1.0.0
- Complete rewrite of the error determination and correction logic to allow for locations further off from celestial pole and meridian
- Show the initial error amount in smaller numbers below the adjusted error
- Display a shadow rectangle showing the original error for reference behind the adjustet error rectangle

## Version 1.0.0.8
- Added a dedicated changelog file to the repository
- Fix: When using debayered images the plugin would close on the final step with an error

## Version 1.0.0.7
- Fix: Azimuth error could sometimes exceed 180° instead of showing a negative error instead

## Version 1.0.0.6
- Fix: Azimuth error for southern hemisphere was calculated incorrectly

## Version 1.0.0.5
- Initial release using the new plugin manager approach, making the plugin available for download inside N.I.N.A.
