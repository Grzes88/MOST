/**
 * Reordering a list by native drag and drop (HTML5, no library). Bind `handle(index)` on the grip of a row and
 * `target(index)` on the row itself (`v-bind`): only the grip starts a drag, so text in the row's fields can still be
 * selected. The list moves on drop. Keyboard users get up/down buttons next to the rows.
 */
export function useDragReorder(move: (from: number, to: number) => void) {
  const dragging = ref<number | null>(null)
  const over = ref<number | null>(null)

  function reset(): void {
    dragging.value = null
    over.value = null
  }

  function handle(index: number) {
    return {
      draggable: true,
      onDragstart(event: DragEvent) {
        dragging.value = index
        if (event.dataTransfer) {
          event.dataTransfer.effectAllowed = 'move'
          // Firefox starts a drag only with some data.
          event.dataTransfer.setData('text/plain', String(index))
        }
      },
      onDragend: reset,
    }
  }

  function target(index: number) {
    return {
      onDragover(event: DragEvent) {
        if (dragging.value === null) {
          return
        }
        event.preventDefault()
        over.value = index
      },
      onDrop(event: DragEvent) {
        if (dragging.value === null) {
          return
        }
        event.preventDefault()
        if (dragging.value !== index) {
          move(dragging.value, index)
        }
        reset()
      },
    }
  }

  return { handle, target, dragging, over }
}
