import { useEffect, useId, useRef, type ReactNode } from "react";
import { Icon } from "./Icon";

/** A native <dialog>, so focus trapping and Escape-to-close come from the browser. */
export function Modal({ title, onClose, children, wide, small }: { title: string; onClose: () => void; children: ReactNode; wide?: boolean; small?: boolean }) {
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();

  useEffect(() => {
    ref.current?.showModal();
  }, []);

  return (
    <dialog
      ref={ref}
      className={`modal${wide ? " wide" : ""}${small ? " small" : ""}`}
      onClose={onClose}
      // A click on the backdrop lands on the dialog element itself, not on its content.
      onMouseDown={(e) => e.target === ref.current && ref.current.close()}
      aria-labelledby={titleId}
    >
      <header>
        <h2 id={titleId}>{title}</h2>
        <button type="button" className="icon-btn" onClick={onClose} aria-label="Close">
          <Icon name="close" size={16} />
        </button>
      </header>
      <div className="modal-body">{children}</div>
    </dialog>
  );
}

/** Shows a failed operation's message inside a form. */
export function FormError({ message }: { message?: string }) {
  return message ? (
    <p className="form-error" role="alert">
      <Icon name="alert" size={16} />
      <span>{message}</span>
    </p>
  ) : null;
}
