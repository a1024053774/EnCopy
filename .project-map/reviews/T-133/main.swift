import AppKit
import Carbon

func exercise(_ raw: Int, _ code: Int, _ expected: String) {
  let key = String(UnicodeScalar(raw)!)
  let event = NSEvent.keyEvent(
    with: .keyDown, location: .zero, modifierFlags: [.control, .option], timestamp: 0,
    windowNumber: 0, context: nil, characters: key, charactersIgnoringModifiers: key,
    isARepeat: false, keyCode: UInt16(code))!
  let shortcut = Shortcut(event: event)!
  let actual = shortcut.display
  precondition(shortcut.key == key && shortcut.keyCode == code && shortcut.matches(event))
  if actual != "⌃⌥" + expected {
    failed += 1
    print("expected", expected, "got", actual.unicodeScalars.map { String($0.value, radix: 16) })
  }
  total += 1
}
var failed = 0
var total = 0
exercise(0x62, kVK_ANSI_B, "B")
exercise(0x20, kVK_Space, "Space")
for n in 1...35 { exercise(0xF703 + n, n == 6 ? kVK_F6 : 0, "F\(n)") }
for (raw, code, label) in [
  (0xF700, kVK_UpArrow, "↑"), (0xF701, kVK_DownArrow, "↓"), (0xF702, kVK_LeftArrow, "←"),
  (0xF703, kVK_RightArrow, "→"), (13, kVK_Return, "↩"), (3, kVK_ANSI_KeypadEnter, "⌤"),
  (9, kVK_Tab, "⇥"), (0x7F, kVK_Delete, "⌫"), (0x1B, kVK_Escape, "⎋"),
  (0xF728, kVK_ForwardDelete, "⌦"), (0xF729, kVK_Home, "↖"), (0xF72B, kVK_End, "↘"),
  (0xF72C, kVK_PageUp, "⇞"), (0xF72D, kVK_PageDown, "⇟"),
] { exercise(raw, code, label) }
for value in Array(0xF700...0xF747) + Array(1...31) + [127, 0xE000, 0xFEFF] {
  let s = Shortcut(keyCode: 0, modifiers: [.control, .option], key: String(UnicodeScalar(value)!))
  let label = s.display
  let legitimate = label.unicodeScalars.allSatisfy {
    ![.privateUse, .control, .format].contains($0.properties.generalCategory)
  }
  if s.hasReadableLabel != legitimate {
    failed += 1
    print("unreadable label", value)
  }
  total += 1
}
print("Cases including all AppKit special key values and controls:", total, "failed", failed)
exit(failed == 0 ? 0 : 1)
