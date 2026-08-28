import { fireEvent, render, screen } from "@testing-library/react";
import "@testing-library/jest-dom";
import Loading from "../app/loading";
import ErrorPage from "../app/error";

describe("route boundaries", () => {
  it("announces loading state to assistive technology", () => {
    render(<Loading />);

    expect(screen.getByRole("status")).toHaveAttribute("aria-busy", "true");
    expect(screen.getByText("Loading backend message…")).toBeVisible();
  });

  it("offers keyboard-usable retry without exposing internal error", () => {
    const reset = jest.fn();
    render(<ErrorPage error={new Error("secret stack trace")} reset={reset} />);

    expect(screen.getByRole("heading", { level: 1 })).toHaveTextContent("Backend unavailable");
    expect(screen.queryByText("secret stack trace")).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(reset).toHaveBeenCalledTimes(1);
  });
});
