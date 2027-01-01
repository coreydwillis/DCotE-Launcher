# Controllers

> Play with an Xbox or PlayStation controller, with a modern button layout.

The PC version only supports keyboard and mouse. The launcher turns controller input into your key bindings, so a change
to your bindings applies to the controller too. Mouse and keyboard keep working, and you can connect or disconnect the
controller at any time.

## Supported Controllers

| Controller | Connection |
|---|---|
| Xbox One, Xbox Series, and other XInput controllers | Any that Windows supports |
| DualShock 4 (PS4) | USB or Bluetooth |
| DualSense and DualSense Edge (PS5) | USB or Bluetooth |
| Nintendo Switch Pro Controller | USB or Bluetooth |

PlayStation and Nintendo Switch Pro controllers don't need Steam Input or DS4Windows. If an XInput controller is also connected, it's used first; then PlayStation, then Switch Pro. On Switch Pro, face buttons follow physical position (B=Action, A=Crouch, Y=Reload, X=Jump by default) and gyro lean/aim are supported over full 0x30 reports.

## Layout

The default layout follows current first-person games.

| Button | Action | Button | Action |
|---|---|---|---|
| Left stick | Move (speed follows the tilt) | LB / L1 | Quick heal |
| Right stick | Look | RB / R1 | Next weapon |
| RT / R2 | Fire | Right stick click | Sneak (hold or toggle, follows the game's own setting) |
| LT / L2 | Aim | View / Share / Create | Inventory |
| A / Cross | Action | Start / Options | Menu |
| B / Circle | Crouch | D-pad up | Skip scene |
| X / Square | Reload | D-pad down | Show or hide weapon |
| Y / Triangle | Jump | D-pad left and right | Lean left or right |

In menus, the d-pad selects entries, either stick moves the pointer, A or Cross confirms, and Start or Options goes back.

## Analog Walking

Walking speed follows how far you tilt the stick, as on the Xbox. A light tilt creeps, and a full tilt moves at normal
speed.

You can walk in any direction. Within 15 degrees of straight ahead or sideways, you walk exactly straight, so you don't
have to hold the stick perfectly.

## Analog Lean

The d-pad leans left and right. To lean with the stick instead, turn on **Analog lean** on the **Controller** page.
On Windows, then pick a **Lean control**: hold L3 and tilt (default), click L3 to switch leaning on or off and then tilt, or hold
the aim trigger (LT or L2) and tilt the left stick left or right. The tilt sets how far you lean.

### Button layout (all controllers)

On Windows, the Controller page lets you choose what each button does: A, B, X, Y, LB, RB, R3, View and the four D-pad directions can each be set to Action, Crouch, Reload, Jump, Quick heal, Inventory, Sneak, Skip, Holster, Lean left, Lean right, Cycle weapons, or nothing. The default is the layout in the diagram, and the diagram updates as you change it. The triggers, L3 and Menu keep their jobs. The same layout applies to Xbox and PlayStation controllers. **Reset Controller defaults** puts it back. On macOS and Linux the same options are on the Controller page in the full settings view (not Simple), and the layout list and diagram follow your choices.

### Weapon wheel (all controllers)

On Windows, set **Weapon wheel button** to a button (it is off by default). Hold it and a ring of eight numbered slots appears. Point the right stick at a slot and let go to switch to that weapon. The view stops turning while the wheel is open, and the chosen button does nothing else. The slots follow the game's weapon slots 1 to 8, so a slot you do not own does nothing. macOS and Linux do not have this option yet.

### Touchpad (DualShock 4 and DualSense)

On Windows, choose **Touchpad mode**. **Mouse cursor** (the default) moves the mouse with your finger. **Buttons** turns a click on the left or right half of the touchpad into a controller button, for example Back and Start, which are small on these pads. Pick the button for each half with **Touchpad left half** and **Touchpad right half** (Back, Start, A, B, X, Y, LB, RB, L3, R3 or a D-pad direction). A click near the middle does nothing. Xbox and other controllers have no touchpad. On macOS and Linux, turn on **Touchpad as buttons** and pick the two halves in the full settings view. Those platforms have no touchpad cursor, so the touchpad does nothing when it is off.

### Gyro (DualShock 4 and DualSense)

PlayStation DualShock 4 and DualSense controllers can use their motion sensors, over USB or Bluetooth. Xbox and other controllers have no gyro, and the launcher says so on the Controller page. Choose one **Gyro mode**: **Gyro lean** (tilt the controller left or right to lean), **Gyro aim** (turn the controller to look), or **Gyro aim only while holding LT/L2**. You cannot use gyro lean and gyro aim at the same time. **Gyro sensitivity** scales aim speed, or how little tilt gives a full lean. If the lean goes the wrong way, turn on **Invert gyro lean**. Gyro aim up and down follows **Invert Y axis**. On macOS and Linux the options are on the Controller page in the full settings view (not Simple). Gyro is off by default and is new, so please report how it feels on your controller.

## Settings

The launcher's **Controller** page has the camera speed, vertical inversion, vibration, and analog lean settings.
Vibration works with XInput controllers only. See [Using the Launcher](launcher.md#controller).

## Related

- [Use the Launcher With a Controller](launcher.md#use-the-launcher-with-a-controller)
- [Technical Notes](technical-notes.md#controller)
