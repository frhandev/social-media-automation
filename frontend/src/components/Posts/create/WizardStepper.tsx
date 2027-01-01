import { Check } from "lucide-react";
import { cn } from "@/lib/utils";

const STEPS = ["Media", "Platforms", "Content", "Review", "Publish"] as const;

export type WizardStep = 1 | 2 | 3 | 4 | 5;

type Props = {
  step: WizardStep;
  disabled?: boolean;
  onStepChange: (step: WizardStep) => void;
};

export default function WizardStepper({
  step,
  disabled = false,
  onStepChange,
}: Props) {
  return (
    <nav className="wizard-steps" aria-label="Create post steps">
      {STEPS.map((label, index) => {
        const number = (index + 1) as WizardStep;

        const isActive = number === step;
        const isComplete = number < step;
        const isAvailable = number <= step;

        return (
          <button
            key={label}
            type="button"
            disabled={disabled || !isAvailable}
            aria-current={isActive ? "step" : undefined}
            className={cn(
              "wizard-step",
              isActive && "active",
              isComplete && "complete",
              !isAvailable && "opacity-40",
            )}
            onClick={() => onStepChange(number)}
          >
            <span>{isComplete ? <Check size={15} /> : `0${number}`}</span>

            {label}
          </button>
        );
      })}
    </nav>
  );
}
