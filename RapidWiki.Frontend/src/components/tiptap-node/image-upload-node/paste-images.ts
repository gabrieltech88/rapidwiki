import { Plugin } from "@tiptap/pm/state"
import type { EditorView } from "@tiptap/pm/view"
import { api } from "@/api/api"
import { IMAGE_UPLOAD_NODE } from "@/lib/procedure-content"
import { MAX_FILE_SIZE } from "@/lib/tiptap-utils"
import type { UploadFunction } from "./image-upload-node-extension"

type ImageAttributes = Record<string, string | number | null>
type PastedImage = {
  attrs: ImageAttributes
  file: (signal: AbortSignal) => File | Promise<File>
}

const managedImage = /(?:^|(?:^|\/)arquivo\/image\/)([a-f0-9]{32}\.(?:jpe?g|png|webp|gif))$/i

function embeddedFile(src: string): File {
  const separator = src.indexOf(",")
  const metadata = src.slice(0, separator)
  const type = /^data:(image\/[\w.+-]+)(?:;[^;,]+)*;base64$/i.exec(metadata)?.[1]
  if (separator < 0 || !type) {
    throw new Error("A imagem incorporada é inválida. Salve a imagem e envie pelo botão de upload.")
  }

  const encoded = src.slice(separator + 1).replace(/\s/g, "")
  const bytes = Math.floor(encoded.replace(/=+$/, "").length * 3 / 4)
  if (bytes > MAX_FILE_SIZE) throw new Error("A imagem deve possuir no máximo 5 MB.")

  try {
    return new File([Uint8Array.from(atob(encoded), char => char.charCodeAt(0))],
      `imagem-colada.${type.split("/")[1]}`, { type })
  } catch {
    throw new Error("A imagem incorporada é inválida. Salve a imagem e envie pelo botão de upload.")
  }
}

async function readImage(url: string, name: string, signal: AbortSignal): Promise<File> {
  const response = await fetch(url, { credentials: "include", signal }).catch(() => {
    signal.throwIfAborted()
    throw new Error("Não foi possível carregar a imagem copiada.")
  })
  if (response.status === 401) throw new Error("Sessão inválida ou expirada. Entre novamente.")
  if (response.status === 403) throw new Error("Você não possui permissão para ler a imagem copiada.")
  if (!response.ok) throw new Error("A imagem copiada está indisponível.")
  const blob = await response.blob()
  return new File([blob], name, { type: blob.type })
}

function prepareImage(element: HTMLImageElement, clipboardFile?: File): PastedImage | undefined {
  const src = element.getAttribute("src")?.trim() ?? ""
  const attrs = {
    alt: element.getAttribute("alt"),
    title: element.getAttribute("title"),
    width: element.width || null,
    height: element.height || null,
    align: element.getAttribute("data-align"),
  }

  if (/^data:/i.test(src)) return { attrs, file: () => embeddedFile(src) }

  const name = managedImage.exec(src.split(/[?#]/, 1)[0])?.[1]
  if (name) {
    return { attrs, file: signal => readImage(api.getUri({ url: `/arquivo/image/${name}` }), name, signal) }
  }

  if (clipboardFile) return { attrs, file: () => clipboardFile }
  if (/^blob:/i.test(src)) return { attrs, file: signal => readImage(src, "imagem-colada", signal) }
  if (/^(?:https?:)?\/\//i.test(src)) return undefined

  return { attrs, file: () => {
    throw new Error("A imagem copiada está indisponível. Salve a imagem e envie pelo botão de upload.")
  } }
}

function placeholders(view: EditorView) {
  const nodes = new Map<string, { pos: number; size: number }>()
  view.state.doc.descendants((node, pos) => {
    if (node.type.name === IMAGE_UPLOAD_NODE && node.attrs.pasteId) {
      nodes.set(node.attrs.pasteId, { pos, size: node.nodeSize })
    }
  })
  return nodes
}

export function pasteImages(upload: UploadFunction, report?: (inserted: number, errors: string[]) => void) {
  const active = new Map<string, AbortController>()
  let inserting = false

  return new Plugin({
    props: {
      handlePaste(view, event) {
        if (inserting || !view.editable || !event.clipboardData) return false

        const clipboard = event.clipboardData
        const files = Array.from(clipboard.files).filter(file => file.type.startsWith("image/"))
        const template = document.createElement("template")
        template.innerHTML = clipboard.getData("text/html")
        const elements = Array.from(template.content.querySelectorAll("img"))
        const images = new Map<string, PastedImage>()

        const placeholder = (image: PastedImage) => {
          const id = crypto.randomUUID()
          images.set(id, image)
          active.set(id, new AbortController())
          const node = document.createElement("div")
          node.dataset.type = "image-upload"
          node.dataset.pasteId = id
          return node
        }

        template.content.querySelectorAll("[data-paste-id]").forEach(node => node.removeAttribute("data-paste-id"))
        const localElements = elements.filter(element =>
          /^(?:blob:|cid:|file:)/i.test(element.getAttribute("src")?.trim() ?? ""))
        elements.forEach((element, index) => {
          const fileIndex = elements.length === files.length ? index : localElements.indexOf(element)
          const file = localElements.length === files.length || elements.length === files.length
            ? files[fileIndex] : undefined
          const image = prepareImage(element, file)
          if (image) element.replaceWith(placeholder(image))
        })
        if (!elements.length) {
          files.forEach(file => template.content.append(placeholder({ attrs: {}, file: () => file })))
        }
        if (!images.size) return false

        // Use the editor's clipboard parser to retain the structure around the placeholders.
        inserting = true
        try {
          view.pasteHTML(template.innerHTML)
        } finally {
          inserting = false
        }

        const insertedNodes = placeholders(view)
        void Promise.all(Array.from(images, async ([id, image]) => {
          const controller = active.get(id)
          if (!controller || !insertedNodes.has(id)) {
            active.delete(id)
            return { error: "Não foi possível inserir a imagem colada no editor." }
          }

          try {
            const file = await image.file(controller.signal)
            const src = await upload(file, undefined, controller.signal)
            const node = placeholders(view).get(id)
            if (controller.signal.aborted || !node) return {}
            const alt = image.attrs.alt ?? file.name.replace(/\.[^/.]+$/, "")
            const attrs = Object.fromEntries(Object.entries(image.attrs).filter(([, value]) => value !== null))
            const uploaded = view.state.schema.nodes.image.create({ ...attrs, src, alt })
            view.dispatch(view.state.tr.replaceWith(node.pos, node.pos + node.size, uploaded).setMeta("addToHistory", false))
            return { inserted: true }
          } catch (error) {
            if (controller.signal.aborted) return {}
            const node = placeholders(view).get(id)
            if (node) view.dispatch(view.state.tr.delete(node.pos, node.pos + node.size).setMeta("addToHistory", false))
            return { error: error instanceof Error ? error.message : "Não foi possível enviar a imagem colada." }
          } finally {
            active.delete(id)
          }
        })).then(results => {
          const inserted = results.filter(result => result.inserted).length
          const errors = [...new Set(results.flatMap(result => result.error ? [result.error] : []))]
          if (!view.isDestroyed && (inserted || errors.length)) report?.(inserted, errors)
        })
        return true
      },
    },
    appendTransaction(transactions, _previous, state) {
      if (!transactions.some(transaction => transaction.docChanged)) return null
      const stale: { pos: number; size: number }[] = []
      state.doc.descendants((node, pos) => {
        if (node.type.name === IMAGE_UPLOAD_NODE && node.attrs.pasteId && !active.has(node.attrs.pasteId)) {
          stale.push({ pos, size: node.nodeSize })
        }
      })
      if (!stale.length) return null
      return stale.reverse().reduce((tr, node) => tr.delete(node.pos, node.pos + node.size), state.tr)
        .setMeta("addToHistory", false)
    },
    view() {
      return {
        update(view, previous) {
          if (!active.size || view.state.doc.eq(previous.doc)) return
          const nodes = placeholders(view)
          for (const [id, controller] of active) {
            if (!nodes.has(id)) {
              controller.abort()
              active.delete(id)
            }
          }
        },
        destroy() {
          active.forEach(controller => controller.abort())
          active.clear()
        },
      }
    },
  })
}
